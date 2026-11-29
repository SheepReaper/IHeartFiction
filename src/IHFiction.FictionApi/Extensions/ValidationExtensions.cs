using System.ComponentModel.DataAnnotations;

namespace IHFiction.FictionApi.Extensions;


internal static class ValidationExtensions
{
    extension(IEnumerable<ValidationResult> errors)
    {
        public IResult ValidationProblem()
        {
            return ValidationProblem(errors.ToDictionary());
        }
    }

    extension(IEnumerable<KeyValuePair<string, string[]>> errors)
    {
        public IResult ValidationProblem()
        {
            return Results.ValidationProblem(
            errors: errors,
            type: "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.1");
        }
    }
}
