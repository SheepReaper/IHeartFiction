using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using IHFiction.FictionApi.Extensions;
using IHFiction.FictionApi.Infrastructure;
using IHFiction.SharedKernel.Infrastructure;

using Microsoft.Extensions.Options;

using Error = IHFiction.SharedKernel.Infrastructure.DomainError;

namespace IHFiction.FictionApi.Common;

internal sealed record RoleRepresentation(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("clientRole")] bool ClientRole,
    [property: JsonPropertyName("containerId")] Guid Composite);

internal sealed record ClientRepresentation(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("clientId")] string? ClientId);

internal sealed record KeycloakUserRepresentation(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("username")] string? Username,
    [property: JsonPropertyName("email")] string? Email);

internal sealed class KeycloakAdminService(
    IOptions<KeycloakAdminClientOptions> options,
    IHttpClientFactory httpClientFactory,
    TimeProvider dt,
    FictionApiJsonSerializerContext serializerContext)
{
    internal static class Errors
    {
        public static readonly Error TokenFetch = new("Keycloak.TokenFetch", "Failed to fetch token from Keycloak.");
        public static readonly Error SetRealmRole = new("Keycloak.SetRealmRole", "Failed to set realm role for user.");
        public static readonly Error GetRealmRole = new("Keycloak.GetRealmRole", "Failed to get realm role from Keycloak.");
        public static readonly Error SetResourceRole = new("Keycloak.SetResourceRole", "Failed to set role for user.");
        public static readonly Error GetResourceRole = new("Keycloak.GetResourceRole", "Failed to get role from Keycloak.");
        public static readonly Error GetReource = new("Keycloak.GetResource", "Failed to get resource from Keycloak.");
        public static readonly Error GetUser = new("Keycloak.GetUser", "Failed to query users in Keycloak.");
        public static readonly Error CreateUser = new("Keycloak.CreateUser", "Failed to create a user in Keycloak.");
    }
    private const string GrantType = "client_credentials";
    private readonly TimeSpan _tokenRefreshThreshold = options.Value.TokenRefreshThreshold;
    private readonly string _clientId = options.Value.AuthClientId;
    private readonly string _clientSecret = options.Value.AuthClientSecret;
    private readonly HttpClient _httpClient = httpClientFactory.CreateClient(nameof(KeycloakAdminService));
    private Uri TokenEndpoint => new(_httpClient.BaseAddress!, $"realms/{options.Value.Realm}/protocol/openid-connect/token/");
    private Uri RealmRolesEndpoint => new(_httpClient.BaseAddress!, $"admin/realms/{options.Value.Realm}/roles/");
    private Uri UsersEndpoint => new(_httpClient.BaseAddress!, $"admin/realms/{options.Value.Realm}/users/");
    private Uri ResourcesEndpoint => new(_httpClient.BaseAddress!, $"admin/realms/{options.Value.Realm}/clients/");

    public async Task<Result<Guid?>> FindUserIdByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        Result<string> tokenResult = await GetAccessTokenAsync(cancellationToken);
        if (tokenResult.IsFailure)
        {
            return tokenResult.DomainError;
        }


        using HttpRequestMessage request = new(
            HttpMethod.Get,
            new Uri(UsersEndpoint, $"?email={Uri.EscapeDataString(email)}&exact=true"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenResult.Value);
        using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Errors.GetUser;
        }


        KeycloakUserRepresentation[]? users = await response.Content.ReadFromJsonAsync<KeycloakUserRepresentation[]>(cancellationToken);
        return users is { Length: > 0 } ? (Guid?)users[0].Id : null;
    }

    public async Task<Result<Guid>> CreateVerifiedUserAsync(string email, CancellationToken cancellationToken = default)
    {
        Result<string> tokenResult = await GetAccessTokenAsync(cancellationToken);
        if (tokenResult.IsFailure)
        {
            return tokenResult.DomainError;
        }


        using HttpRequestMessage request = new(HttpMethod.Post, UsersEndpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenResult.Value);
        request.Content = JsonContent.Create(new
        {
            username = email,
            email,
            enabled = true,
            emailVerified = true,
        });

        using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode || response.Headers.Location is not { } location)
        {

            return Errors.CreateUser;
        }


        string? idSegment = location.Segments.LastOrDefault()?.Trim('/');
        return Guid.TryParse(idSegment, out Guid id) ? id : Errors.CreateUser;
    }


    private string? _token;
    private DateTime? _tokenExpiration;
    private readonly ConcurrentDictionary<(string, bool), RoleRepresentation> _roles = new();
    private readonly ConcurrentDictionary<string, ClientRepresentation> _clients = new();

    private async Task<Result<string>> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        // if token not null and not expiring within threshold, return token
        return (_token is not null && _tokenExpiration is not null && _tokenExpiration > dt.GetUtcNow().Add(_tokenRefreshThreshold))
            ? _token
            : await FetchNewAccessTokenAsync(cancellationToken);
    }

    private async Task<Result<string>> FetchNewAccessTokenAsync(CancellationToken cancellationToken)
    {
        using FormUrlEncodedContent body = new(new Dictionary<string, string>
        {
            ["grant_type"] = GrantType,
            ["client_id"] = _clientId,
            ["client_secret"] = _clientSecret
        });

        HttpResponseMessage response = await _httpClient.PostAsync(TokenEndpoint, body, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return Errors.TokenFetch;
        }


        string content = await response.Content.ReadAsStringAsync(cancellationToken);

        try
        {
            Dictionary<string, JsonElement>? token = JsonSerializer.Deserialize(content, serializerContext.DictionaryStringJsonElement);

            if (token is null)
            {
                return Error.Deserialization;
            }


            if (token.TryGetValue("access_token", out JsonElement accessToken) && token.TryGetValue("expires_in", out JsonElement expiresIn))
            {
                _tokenExpiration = dt.GetUtcNow().AddSeconds(expiresIn.GetInt32()).UtcDateTime;
                _token = accessToken.GetString();

                return _token is null ? Error.Deserialization : (Result<string>)_token;
            }

            return Error.Deserialization;
        }
        catch (Exception e) when (e is JsonException or ArgumentNullException or ArgumentException)
        {
            return Error.Deserialization;
        }
    }

    public async Task<Result> AssignRoleToUserAsync(Guid userId, string roleName, string? clientId = null, CancellationToken cancellationToken = default)
    {
        Result<RoleRepresentation> roleResult = await GetRoleAsync(roleName, clientId, cancellationToken);

        if (roleResult.IsFailure)
        {
            return roleResult.DomainError;
        }


        ClientRepresentation? client = null;

        if (clientId is not null)
        {
            Result<ClientRepresentation> clientResult = await GetClientAsync(clientId, cancellationToken);

            if (clientResult.IsFailure)
            {
                return clientResult.DomainError;
            }


            client = clientResult.Value;
        }

        return roleResult.IsFailure ? roleResult.DomainError : await AssignRoleToUserAsync(userId, roleResult.Value, client, cancellationToken);
    }

    public async Task<Result> AssignRoleToUserAsync(Guid userId, RoleRepresentation role, ClientRepresentation? resource = null, CancellationToken cancellationToken = default)
    {
        Result<string> tokenResult = await GetAccessTokenAsync(cancellationToken);

        if (tokenResult.IsFailure)
        {
            return tokenResult.DomainError;
        }


        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenResult.Value);

        try
        {
            string content = JsonSerializer.Serialize([role], serializerContext.RoleRepresentationArray);

            using StringContent body = new(
                content,
                Encoding.UTF8,
                MediaTypeNames.Application.Json);

            HttpResponseMessage response = await _httpClient.PostAsync(resource is null
                ? new Uri(UsersEndpoint, $"{userId}/role-mappings/realm")
                : new Uri(UsersEndpoint, $"{userId}/role-mappings/clients/{resource.Id}"), body, cancellationToken);

            Error error = resource is null ? Errors.SetRealmRole : Errors.SetResourceRole;

            return response.IsSuccessStatusCode ? Result.Success() : error;
        }
        catch (NotSupportedException)
        {
            return Error.Serialization;
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S1172:Unused method parameters should be removed", Justification = "<Pending>")]
    private async Task<Result<ClientRepresentation>> FetchClientAsync(string clientId, CancellationToken cancellationToken)
    {
        Result<string> tokenResult = await GetAccessTokenAsync(cancellationToken);

        if (tokenResult.IsFailure)
        {
            return tokenResult.DomainError;
        }


        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenResult.Value);

        HttpResponseMessage response = await _httpClient.GetAsync(new Uri(ResourcesEndpoint, $"?clientId={clientId}"), cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return Errors.GetReource;
        }


        ClientRepresentation[]? client = await response.Content.ReadFromJsonAsync(serializerContext.ClientRepresentationArray, cancellationToken);

        return client is null ? Error.Deserialization : client[0];
    }

    private async Task<Result<RoleRepresentation>> FetchRoleAsync(string roleName, string? clientId, CancellationToken cancellationToken)
    {
        Result<string> tokenResult = await GetAccessTokenAsync(cancellationToken);

        if (tokenResult.IsFailure)
        {
            return tokenResult.DomainError;
        }


        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenResult.Value);

        ClientRepresentation? client = null;

        if (clientId is not null)
        {
            Result<ClientRepresentation> clientResult = await GetClientAsync(clientId, cancellationToken);

            if (clientResult.IsFailure)
            {
                return clientResult.DomainError;
            }


            client = clientResult.Value;
        }

        HttpResponseMessage roleResponse = await _httpClient.GetAsync(client is null
            ? new Uri(RealmRolesEndpoint, roleName)
            : new Uri(ResourcesEndpoint, $"{client.Id}/roles/{roleName}"), cancellationToken);

        if (!roleResponse.IsSuccessStatusCode)
        {
            return clientId is null ? Errors.GetRealmRole : Errors.GetResourceRole;
        }


        RoleRepresentation? response = await roleResponse.Content.ReadFromJsonAsync(serializerContext.RoleRepresentation, cancellationToken);

        return response is null ? Error.Deserialization : response;
    }

    private async Task<Result<RoleRepresentation>> GetRoleAsync(string roleName, string? clientId, CancellationToken cancellationToken)
    {
        if (_roles.TryGetValue((roleName, clientId is null), out RoleRepresentation? role))
        {
            return role;
        }


        Result<RoleRepresentation> result = await FetchRoleAsync(roleName, clientId, cancellationToken);

        if (!result.IsSuccess)
        {
            return result.DomainError;
        }


        _roles.TryAdd((roleName, clientId is null), result.Value);

        return result;
    }

    private async Task<Result<ClientRepresentation>> GetClientAsync(string clientId, CancellationToken cancellationToken)
    {
        if (_clients.TryGetValue(clientId, out ClientRepresentation? client))
        {
            return client;
        }


        Result<ClientRepresentation> result = await FetchClientAsync(clientId, cancellationToken);

        if (!result.IsSuccess)
        {
            return result.DomainError;
        }


        _clients.TryAdd(clientId, result.Value);

        return result;
    }
}
