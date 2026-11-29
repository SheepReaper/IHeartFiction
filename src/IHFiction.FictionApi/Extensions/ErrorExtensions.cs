using IHFiction.SharedKernel.Infrastructure;

using Microsoft.AspNetCore.Http.HttpResults;

namespace IHFiction.FictionApi.Extensions;

internal static class ErrorExtensions
{
    extension(DomainError error)
    {
        public IResult ToProblemDetailsResult()
        {
            Dictionary<string, object?> extensions = new()
            {
                {"domainError", new{error.Code, error.Description}}
            };

            return Results.Problem(
                statusCode: GetStatusCode(error.Code),
                extensions: extensions);
        }

        public ProblemHttpResult ToProblemDetailsTypedResult()
        {
            Dictionary<string, object?> extensions = new()
            {
                {"domainError", new{error.Code, error.Description}}
            };

            return TypedResults.Problem(statusCode: GetStatusCode(error.Code),
                extensions: extensions);
        }
    }


    private static int GetStatusCode(string code)
    {
        return code.Split('.').LastOrDefault()?.ToUpperInvariant() switch
        {
            // Limit to 400, 401, 403, 404, 405, 406, 408,
            // 409, 412, 415, 422, 426, 500, 502, 503, 504
            // As those are the ones configured in problem details defaults
            "UNAUTHENTICATED" => StatusCodes.Status401Unauthorized,
            "UNAUTHORIZED" => StatusCodes.Status403Forbidden,
            "NOTAUTHORIZED" => StatusCodes.Status403Forbidden,
            "NOTREGISTERED" => StatusCodes.Status403Forbidden,
            "INVALIDCLAIMS" => StatusCodes.Status403Forbidden,
            "INSUFFICIENTPERMISSIONS" => StatusCodes.Status403Forbidden,
            "NOTFOUND" => StatusCodes.Status404NotFound,
            "NOCONTENT" => StatusCodes.Status404NotFound,
            "ALREADYDELETED" => StatusCodes.Status404NotFound,
            var suffix when suffix?.EndsWith("NOTFOUND", StringComparison.Ordinal) == true => StatusCodes.Status404NotFound,
            "CONFLICT" => StatusCodes.Status409Conflict,
            "EXISTS" => StatusCodes.Status409Conflict,
            var suffix when suffix?.StartsWith("INVALID", StringComparison.Ordinal) == true => StatusCodes.Status400BadRequest,
            "CONCURRENCYCONFLICT" => StatusCodes.Status500InternalServerError,
            "SAVEFAILED" => StatusCodes.Status500InternalServerError,
            "CONNECTIONFAILED" => StatusCodes.Status500InternalServerError,
            _ => StatusCodes.Status500InternalServerError
        };
    }

}
