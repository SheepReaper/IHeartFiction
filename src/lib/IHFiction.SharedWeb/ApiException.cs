using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

using IHFiction.SharedKernel.Infrastructure;

namespace IHFiction.SharedWeb;

[SuppressMessage("Design", "CA1032:Implement standard exception constructors", Justification = "Extending generated partial")]
public partial class ApiException
{
    public Result<TResult> ToResult<TResult>()
    {
        return ToDomainError(this);
    }

    public Result ToResult()
    {
        return ToDomainError(this);
    }

    public DomainError ToDomainError()
    {
        return ToDomainError(this);
    }


    public static DomainError ToDomainError<TEx>(ApiException<TEx> ex)
    {
        ArgumentNullException.ThrowIfNull(ex);

        DomainError? domainError = ReadDomainError(ex.Response) ?? ReadDomainError(JsonSerializer.Serialize(ex.Result));
        if (domainError is not null)
        {
            return domainError;
        }


        string? description = null;

        if (ex.Result is HttpValidationProblemDetails vp)
        {
            string flatErrors = string.Join("; ", vp.Errors.Select(static e => $"{e.Key}: {string.Join(", ", e.Value)}"));

            description = $"{vp.Title}: {vp.Detail} :: {flatErrors}";
        }
        else if (ex.Result is ProblemDetails pd)
        {
            description = $"{pd.Title}: {pd.Detail}";
        }

        return new DomainError(nameof(ApiException), BuildDescription(ex, description ?? ex.Response));
    }

    public static DomainError ToDomainError(ApiException ex)
    {
        ArgumentNullException.ThrowIfNull(ex);

        if (ex is ApiException<HttpValidationProblemDetails> validation)
        {
            return ToDomainError(validation);
        }


        if (ex is ApiException<ProblemDetails> problem)
        {
            return ToDomainError(problem);
        }


        DomainError? domainError = ReadDomainError(ex.Response);
        return domainError is not null ? domainError : new DomainError(nameof(ApiException), BuildDescription(ex, ex.Response));
    }

    private static DomainError? ReadDomainError(string response)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(response);
            return document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("domainError", out JsonElement error)
                || error.ValueKind != JsonValueKind.Object
                || !error.TryGetProperty("code", out JsonElement code)
                || code.ValueKind != JsonValueKind.String
                || !error.TryGetProperty("description", out JsonElement description)
                || description.ValueKind != JsonValueKind.String
                ? null
                : new DomainError(code.GetString()!, description.GetString());
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string BuildDescription(ApiException ex, string baseDescription)
    {
        ArgumentNullException.ThrowIfNull(ex);

        string status = $"HTTP {ex.StatusCode}";

        return ex.InnerException is null
            ? $"{status}: {baseDescription}"
            : $"{status}: {baseDescription} :: Inner: {ex.InnerException.GetType().Name}: {ex.InnerException.Message}";
    }

    public static implicit operator DomainError(ApiException ex)
    {
        return ToDomainError(ex);
    }


    public static Result<TResult> ToResult<TResult, TEx>(ApiException<TEx> ex)
    {
        return ToDomainError(ex);
    }


    public static Result<TResult> ToResult<TResult>(ApiException ex)
    {
        return ToDomainError(ex);
    }


    public static implicit operator Result(ApiException ex)
    {
        return ToDomainError(ex);
    }

}

[SuppressMessage("Design", "CA1032:Implement standard exception constructors", Justification = "Extending generated partial")]
public partial class ApiException<TResult>
{
    public DomainError ToDomainError(ApiException<TResult> ex)
    {
        return ToDomainError<TResult>(ex);
    }


    public static implicit operator DomainError(ApiException<TResult> ex)
    {
        return ToDomainError<TResult>(ex);
    }


    public Result<TResultT> ToResult<TResultT>(ApiException<TResult> ex)
    {
        return ToResult<TResultT, TResult>(ex);
    }


    public static implicit operator Result(ApiException<TResult> ex)
    {
        return ToResult<TResult>((ApiException)ex);
    }

}
