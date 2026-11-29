using System.ComponentModel.DataAnnotations;

namespace IHFiction.FictionApi.Extensions;

internal static class ValidationResultExtensions
{
    extension(ValidationResult result)
    {
        public Dictionary<string, string?[]> ToDictionary()
        {
            return result.MemberNames.ToDictionary(member => member, member => new string?[] { result.ErrorMessage });
        }
    }

    extension(IEnumerable<ValidationResult> results)
    {
        public Dictionary<string, string[]> ToDictionary()
        {
            return results.SelectMany(result => result.MemberNames.Select(member => (member, result.ErrorMessage ?? string.Empty)))
                .GroupBy(pair => pair.member, pair => pair.Item2)
                .ToDictionary(group => group.Key, group => group.ToArray());
        }
    }

}
