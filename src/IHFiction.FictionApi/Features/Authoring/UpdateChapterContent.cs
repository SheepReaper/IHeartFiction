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
using IHFiction.SharedKernel.Markdown;
using IHFiction.SharedKernel.Validation;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using MongoDB.Bson;
using MongoDB.Driver;

namespace IHFiction.FictionApi.Features.Authoring;

internal sealed class UpdateChapterContent(
    FictionDbContext context,
    IMongoCollection<WorkBody> workBodies,
    AuthorizationService authorizationService,
    TimeProvider dateTimeProvider,
    IOptions<MarkdownOptions> markdownOptions,
    IHostEnvironment environment) : IUseCase, INameEndpoint<UpdateChapterContent>
{
    internal static class Errors
    {
        // Use common errors for infrastructure concerns
        public static readonly DomainError ConcurrencyConflict = CommonErrors.Database.ConcurrencyConflict;
        public static readonly DomainError DatabaseError = CommonErrors.Database.SaveFailed;

        // Business logic errors specific to chapter content updates
        public static readonly DomainError ContentNotFound = new("UpdateChapterContent.NotFound", "Chapter content not found.");
    }

    /// <summary>
    /// Request model for updating chapter content.
    /// </summary>
    /// <param name="Content">The updated content of the chapter in markdown format</param>
    /// <param name="Note1">Optional note field that can contain additional information about the chapter</param>
    /// <param name="Note2">Optional second note field for additional author notes or comments</param>
    internal sealed record UpdateChapterContentBody(
        [property: Required(ErrorMessage = "Content is required.")]
        [property: StringLength(1000000, MinimumLength = 1, ErrorMessage = "Content must be between 1 and 1,000,000 characters.")]
        [property: NoHarmfulContent]
        string? Content = null,

        [property: StringLength(5000, ErrorMessage = "Note1 must be 5000 characters or less.")]
        [property: NoHarmfulContent]
        string? Note1 = null,

        [property: StringLength(5000, ErrorMessage = "Note2 must be 5000 characters or less.")]
        [property: NoHarmfulContent]
        string? Note2 = null
    );

    internal sealed record UpdateChapterContentQuery(
        [property: StringLength(50, ErrorMessage = "Fields must be 50 characters or less.")]
        [property: ShapesType<UpdateChapterContentResponse>]
        string Fields = ""
    ) : IDataShapingSupport;

    /// <summary>
    /// Response model for updating chapter content.
    /// </summary>
    /// <param name="ChapterId">Unique identifier of the updated chapter</param>
    /// <param name="ChapterTitle">Title of the chapter</param>
    /// <param name="ContentId">Unique identifier for the content document</param>
    /// <param name="Content">Updated content of the chapter in markdown format</param>
    /// <param name="Note1">Updated content of the top author note in markdown format</param>
    /// <param name="Note2">Updated content of the bottom author note in markdown format</param>
    /// <param name="ContentUpdatedAt">When the content was last updated</param>
    /// <param name="ChapterUpdatedAt">When the chapter metadata was last updated</param>
    internal sealed record UpdateChapterContentResponse(
        Ulid ChapterId,
        string ChapterTitle,
        ObjectId ContentId,
        string Content,
        string? Note1,
        string? Note2,
        DateTime ContentUpdatedAt,
        DateTime ChapterUpdatedAt);

    public async Task<Result<UpdateChapterContentResponse>> HandleAsync(
        Ulid id,
        UpdateChapterContentBody body,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken cancellationToken = default)
    {
        // Authorize chapter access using centralized authorization service
        Result<ChapterAuthorizationResult> authResult = await authorizationService.AuthorizeChapterAccessAsync(
            id,
            claimsPrincipal,
            StoryAccessLevel.Edit,
            cancellationToken: cancellationToken);

        if (authResult.IsFailure)
        {
            return authResult.DomainError;
        }


        ChapterAuthorizationResult authorizationResult = authResult.Value;
        Chapter chapter = authorizationResult.Chapter;

        // Sanitize input using markdown-aware sanitization
        MarkdownOptions options = markdownOptions.Value;
        bool isDevelopment = environment.IsDevelopment();

        string sanitizedContent = MarkdownSanitizer.SanitizeContent(body.Content, options, isDevelopment);
        string? sanitizedNote1 = MarkdownSanitizer.SanitizeNote(body.Note1, options, isDevelopment);
        string? sanitizedNote2 = MarkdownSanitizer.SanitizeNote(body.Note2, options, isDevelopment);

        try
        {
            DateTime now = dateTimeProvider.GetUtcNow().UtcDateTime;

            UpdateResult r = await workBodies.UpdateOneAsync(wb => wb.Id == chapter.WorkBodyId, Builders<WorkBody>.Update
                .Set(wb => wb.Content, sanitizedContent)
                .Set(wb => wb.Note1, sanitizedNote1)
                .Set(wb => wb.Note2, sanitizedNote2)
                .Set(wb => wb.UpdatedAt, now), cancellationToken: cancellationToken);

            if (r is { ModifiedCount: 0 })
            {

                throw new DbUpdateException("Failed to update chapter content in the database.");
            }

            // Save changes to both databases

            await context.SaveChangesAsync(cancellationToken);

            return new UpdateChapterContentResponse(
                chapter.Id,
                chapter.Title,
                chapter.WorkBodyId,
                sanitizedContent,
                sanitizedNote1,
                sanitizedNote2,
                now,
                chapter.UpdatedAt);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Errors.ConcurrencyConflict;
        }
        catch (DbUpdateException)
        {
            return Errors.DatabaseError;
        }
    }
    public static string EndpointName => nameof(UpdateChapterContent);

    internal sealed class Endpoint : IEndpoint
    {
        public string Name => EndpointName;

        public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder builder)
        {
            return builder.MapPut("chapters/{id:ulid}/content", static async (
                [FromRoute] Ulid id,
                [AsParameters] UpdateChapterContentQuery query,
                [FromBody] UpdateChapterContentBody body,
                UpdateChapterContent useCase,
                LinkService linker,
                ClaimsPrincipal claimsPrincipal,
                CancellationToken cancellationToken) =>
            {
                Result<UpdateChapterContentResponse> result = await useCase.HandleAsync(id, body, claimsPrincipal, cancellationToken);

                return result
                    .WithLinks(linker, GetOwnChapterContent.EndpointName, values: [new KeyValuePair<string, string?>("id", id.ToString())])
                    .ToOkResult(query);
            })
            .WithSummary("Update Chapter Content")
            .WithDescription("Updates the content of an existing chapter with new markdown content and optional notes. " +
                "Only chapter owners and authorized collaborators can update chapter content. " +
                "The content supports full markdown formatting including images and links. " +
                "Requires authentication and appropriate permissions.")
            .WithTags(ApiTags.Chapters)
            .RequireAuthorization("author")
            .WithStandardResponses(conflict: false)
            .Produces<Linked<UpdateChapterContentResponse>>()
            .Accepts<UpdateChapterContentBody>(MediaTypeNames.Application.Json);
        }
    }
}
