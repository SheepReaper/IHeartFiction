using System.ComponentModel.DataAnnotations;
using System.Net.Mime;
using System.Security.Claims;

using IHFiction.Data.Contexts;
using IHFiction.Data.Stories.Domain;
using IHFiction.FictionApi.Common;
using IHFiction.FictionApi.Extensions;
using IHFiction.FictionApi.Infrastructure;
using IHFiction.SharedKernel.DataShaping;
using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedKernel.Linking;
using IHFiction.SharedKernel.Validation;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IHFiction.FictionApi.Features.Authoring;

internal sealed class UpdateChapterMetadata(
    FictionDbContext context,
    AuthorizationService authorizationService) : IUseCase, INameEndpoint<UpdateChapterMetadata>
{
    internal static class Errors
    {
        public static readonly DomainError ChapterNotFound = new("UpdateChapterMetadata.NotFound", "The specified chapter does not exist.");
        public static readonly DomainError ConcurrencyConflict = CommonErrors.Database.ConcurrencyConflict;
        public static readonly DomainError DatabaseError = CommonErrors.Database.SaveFailed;
        public static readonly DomainError TitleExists = new("UpdateChapterMetadata.TitleExists", "A chapter with this title already exists.");
    }

    /// <summary>
    /// Request body model for updating chapter metadata.
    /// </summary>
    /// <param name="Title">The new title for the chapter.</param>
    internal sealed record UpdateChapterMetadataBody(
        [property: Required(ErrorMessage = "Title is required.")]
        [property: StringLength(200, MinimumLength = 1, ErrorMessage = "Title must be between 1 and 200 characters.")]
        [property: NoHarmfulContent]
        string Title
    );

    internal sealed record UpdateChapterMetadataQuery(
        [property: StringLength(50, ErrorMessage = "Fields must be 50 characters or less.")]
        [property: ShapesType<UpdateChapterMetadataResponse>]
        string Fields = ""
    ) : IDataShapingSupport;

    /// <summary>
    /// Response model for updating chapter metadata.
    /// </summary>
    /// <param name="ChapterId">Unique identifier for the updated chapter.</param>
    /// <param name="ChapterTitle">New title of the chapter.</param>
    /// <param name="UpdatedAt">When the chapter was last updated.</param>
    internal sealed record UpdateChapterMetadataResponse(
        Ulid ChapterId,
        string ChapterTitle,
        DateTime UpdatedAt
    );

    public async Task<Result<UpdateChapterMetadataResponse>> HandleAsync(
        Ulid id,
        UpdateChapterMetadataBody body,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken cancellationToken = default)
    {
        Result<ChapterAuthorizationResult> authResult = await authorizationService.AuthorizeChapterAccessAsync(id, claimsPrincipal, StoryAccessLevel.Edit, cancellationToken: cancellationToken);
        if (authResult.IsFailure)
        {
            return authResult.DomainError;
        }


        Chapter chapter = authResult.Value.Chapter;

        string sanitizedTitle = InputSanitizationService.SanitizeTitle(body.Title);

        if (chapter.Title != sanitizedTitle)
        {
            bool titleExists = chapter.BookId.HasValue
                ? await context.Chapters.AnyAsync(c => c.BookId == chapter.BookId && c.Title == sanitizedTitle && c.Id != id, cancellationToken)
                : await context.Chapters.AnyAsync(c => c.StoryId == chapter.StoryId && c.BookId == null && c.Title == sanitizedTitle && c.Id != id, cancellationToken);

            if (titleExists)
            {

                return Errors.TitleExists;
            }

        }

        chapter.Title = sanitizedTitle;

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Errors.ConcurrencyConflict;
        }
        catch (DbUpdateException)
        {
            return Errors.DatabaseError;
        }

        return new UpdateChapterMetadataResponse(
            chapter.Id,
            chapter.Title,
            chapter.UpdatedAt);
    }
    public static string EndpointName => nameof(UpdateChapterMetadata);

    internal sealed class Endpoint : IEndpoint
    {
        public string Name => EndpointName;

        public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder builder)
        {
            return builder.MapPut("chapters/{id:ulid}", static async (
                [FromRoute] Ulid id,
                [AsParameters] UpdateChapterMetadataQuery query,
                [FromBody] UpdateChapterMetadataBody body,
                UpdateChapterMetadata useCase,
                LinkService linker,
                ClaimsPrincipal claimsPrincipal,
                CancellationToken cancellationToken) =>
            {
                Result<UpdateChapterMetadataResponse> result = await useCase.HandleAsync(id, body, claimsPrincipal, cancellationToken);

                return result
                    .WithLinks(linker, GetOwnChapterContent.EndpointName, values: [new KeyValuePair<string, string?>("id", id.ToString())])
                    .ToOkResult(query);
            })
            .WithSummary("Update Chapter Metadata")
            .WithDescription("Updates the metadata of an existing chapter.")
            .WithTags(ApiTags.Chapters)
            .RequireAuthorization("author")
            .WithStandardResponses()
            .Produces<Linked<UpdateChapterMetadataResponse>>()
            .Accepts<UpdateChapterMetadataBody>(MediaTypeNames.Application.Json);
        }
    }
}
