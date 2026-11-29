using System.ComponentModel.DataAnnotations;
using System.Net.Mime;
using System.Security.Claims;

using IHFiction.Data.Authors.Domain;
using IHFiction.FictionApi.Common;
using IHFiction.FictionApi.Extensions;
using IHFiction.FictionApi.Infrastructure;
using IHFiction.SharedKernel.DataShaping;
using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedKernel.Linking;

using Microsoft.AspNetCore.Mvc;

using Error = IHFiction.SharedKernel.Infrastructure.DomainError;

namespace IHFiction.FictionApi.Features.AccountManagement;

internal sealed class RegisterAsAuthor(
    KeycloakAdminService keycloakAdminService,
    UserService userService) : IUseCase, INameEndpoint<RegisterAsAuthor>
{
    private const string? ClientId = "fiction-api";

    internal static class Errors
    {
        public static readonly Error User = new("RegisterAuthor.GetOrCreateUser", "Failed to get or create user.");
        public static readonly Error SetAuthorRole = new("RegisterAuthor.KeyCloakRole", "Failed to set author role for user.");
    }

    /// <summary>
    /// Request model for registering as an author.
    /// </summary>
    /// <param name="AcceptTerms">Whether the user has accepted the terms and conditions</param>
    internal sealed record RegisterAsAuthorBody(
        [property: AllowedValues([true], ErrorMessage = "You must accept the terms and conditions to become an author.")]
        bool AcceptTerms
    );

    internal sealed record RegisterAsAuthorQuery(
        [property: StringLength(50, ErrorMessage = "Fields must be 50 characters or less.")]
        [property: ShapesType<RegisterAsAuthorResponse>]
        string Fields = ""
    ) : IDataShapingSupport;

    /// <summary>
    /// Response model for registering as an author.
    /// </summary>
    /// <param name="Id">Unique identifier for the author</param>
    /// <param name="UserId">The user ID associated with this author</param>
    /// <param name="Name">Display name of the author</param>
    /// <param name="GravatarEmail">Email address for Gravatar profile picture</param>
    /// <param name="UpdatedAt">When the author profile was last updated</param>
    /// <param name="Profile">Author's profile information including bio</param>
    internal sealed record RegisterAsAuthorResponse(
        Ulid Id,
        Guid UserId,
        string Name,
        string? GravatarEmail,
        DateTime UpdatedAt,
        RaaAuthorProfile Profile);

    /// <summary>
    /// Represents an author's profile information.
    /// </summary>
    /// <param name="Bio">Author's biography or description</param>
    /// <param name="SocialLinks">Author social links keyed by type</param>
    internal sealed record RaaAuthorProfile(string? Bio, IEnumerable<RaaAuthorSocialLink> SocialLinks);

    internal sealed record RaaAuthorSocialLink(string Type, string Value);

    public async Task<Result<RegisterAsAuthorResponse>> HandleAsync(
        ClaimsPrincipal claimsPrincipal,
        CancellationToken cancellationToken = default)
    {
        Result<User> userResult = await userService.GetOrCreateUserAsync(claimsPrincipal, cancellationToken);

        if (userResult.IsFailure)
        {
            return userResult.DomainError;
        }


        User user = userResult.Value;

        Result roleAssignResult = await keycloakAdminService.AssignRoleToUserAsync(user.UserId, "author", ClientId, cancellationToken);

        if (roleAssignResult.IsFailure)
        {
            return roleAssignResult.DomainError;
        }


        Result<Author> authorResult = await userService.PromoteToAuthorAsync(user, cancellationToken);

        if (authorResult.IsFailure)
        {
            return authorResult.DomainError;
        }


        Author author = authorResult.Value;

        return new RegisterAsAuthorResponse(
            author.Id,
            author.UserId,
            author.Name,
            author.GravatarEmail,
            author.UpdatedAt,
            new RaaAuthorProfile(
                author.Profile.Bio,
                author.Profile.SocialLinks
                    .OrderBy(link => link.Type)
                    .Select(link => new RaaAuthorSocialLink(link.Type, link.Value))));
    }
    public static string EndpointName => nameof(RegisterAsAuthor);

    internal sealed class Endpoint : IEndpoint
    {
        public string Name => EndpointName;

        public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder builder)
        {
            return builder.MapPost("me/author", static async (
                [AsParameters] RegisterAsAuthorQuery query,
                [FromBody] RegisterAsAuthorBody body,
                RegisterAsAuthor useCase,
                LinkService linker,
                ClaimsPrincipal claimsPrincipal,
                CancellationToken cancellationToken) =>
            {
                Result<RegisterAsAuthorResponse> result = await useCase.HandleAsync(claimsPrincipal, cancellationToken);

                return result
                    .WithLinks(linker, GetOwnAuthorProfile.EndpointName)
                    .ToCreatedResult($"/authors/{result.Value?.Id}", query);
            })
            .WithSummary("Register as Author")
            .WithDescription("Registers the currently authenticated user as an author, enabling them to create and manage stories. " +
                "This process creates an author profile, assigns the author role in the identity system, " +
                "and sets up the necessary permissions for content creation. " +
                "This endpoint requires authentication but not existing author status.")
            .WithTags(ApiTags.Authors)
            .RequireAuthorization() // Requires authentication
            .WithStandardResponses(conflict: false, forbidden: false, notFound: false)
            .Accepts<RegisterAsAuthorBody>(MediaTypeNames.Application.Json)
            .Produces<Linked<RegisterAsAuthorResponse>>(StatusCodes.Status201Created);
        }
    }
}
