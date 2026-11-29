using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace IHFiction.SharedKernel.Sorting;

public static class Extensions
{
    extension(SortMapping[] mappings)
    {
        public void EnsureValid(ISortingSupport request)
        {
            ArgumentNullException.ThrowIfNull(request);

            EnsureValid(mappings, request.Sort);
        }

        public void EnsureValid(string? sortParam = null)
        {
            if (!TryValidate(mappings, out ValidationResult? errors, sortParam))
            {
                throw new ValidationException(errors, null, null);
            }
        }
        public bool Validate(ISortingSupport request)
        {
            // ArgumentNullException.ThrowIfNull(request);

            return TryValidate(mappings, out _, request);
        }

        public bool Validate(string? sortParam = null)
        {
            return TryValidate(mappings, out _, sortParam);
        }


        public bool TryValidate([NotNullWhen(false)] out ValidationResult? errors, ISortingSupport request)
        {
            ArgumentNullException.ThrowIfNull(request);

            return TryValidate(mappings, out errors, request.Sort);
        }

        public bool TryValidate([NotNullWhen(false)] out ValidationResult? errors, string? sortParam = null)
        {
            errors = null;

            if (string.IsNullOrWhiteSpace(sortParam))
            {
                return true;
            }

            // string[] sortFields = [.. sortParam.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(p => p.Split(' ')[0])];

            string[][] sortTerms = [.. sortParam.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(term => term.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))];

            if (sortTerms.Length == 0)
            {
                errors = new ValidationResult("Sort must include at least one field.");
                return false;
            }

            string[] invalidFields = [.. sortTerms
            .Where(parts => parts.Length == 0 || !mappings.Any(mapping =>
                mapping.SortField.Equals(parts[0], StringComparison.OrdinalIgnoreCase)))
            .Select(parts => parts.Length == 0 ? string.Empty : parts[0])];

            if (invalidFields.Length > 0)
            {
                errors = new ValidationResult("Sort field is invalid.", invalidFields);
                return false;
            }

            if (sortTerms.Any(parts => parts.Length > 2 ||
                (parts.Length == 2 &&
                 !parts[1].Equals("asc", StringComparison.OrdinalIgnoreCase) &&
                 !parts[1].Equals("desc", StringComparison.OrdinalIgnoreCase))))
            {
                errors = new ValidationResult("Sort direction must be 'asc' or 'desc'.");
                return false;
            }

            return true;
        }
    }

}
