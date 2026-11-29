using FluentAssertions;

using IHFiction.FictionApi.Extensions;
using IHFiction.SharedKernel.Infrastructure;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace IHFiction.UnitTests.Infrastructure;

public class ErrorExtensionsTests
{
    [Theory]
    [InlineData("MergeCanonicalTags.InvalidSelection", StatusCodes.Status400BadRequest)]
    [InlineData("MergeCanonicalTags.InvalidReason", StatusCodes.Status400BadRequest)]
    [InlineData("RenameCanonicalTag.InvalidTag", StatusCodes.Status400BadRequest)]
    [InlineData("GetStoryContent.NoContent", StatusCodes.Status404NotFound)]
    [InlineData("GetStoryContent.ContentNotFound", StatusCodes.Status404NotFound)]
    [InlineData("GetChapterContent.ChapterNotFound", StatusCodes.Status404NotFound)]
    public void ToProblemDetailsTypedResult_MapsTaxonomyErrorsToClientStatusCodes(
        string code,
        int expectedStatusCode)
    {
        ProblemHttpResult result = new DomainError(code, "Test error").ToProblemDetailsTypedResult();

        result.Should().BeOfType<ProblemHttpResult>();
        result.StatusCode.Should().Be(expectedStatusCode);
    }
}
