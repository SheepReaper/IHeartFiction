using System.ComponentModel.DataAnnotations;
using System.Net.Mime;
using System.Security.Claims;

using IHFiction.Data.Authors.Domain;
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

internal sealed class UpdateBookMetadata(
    FictionDbContext context,
    AuthorizationService authorizationService) : IUseCase, INameEndpoint<UpdateBookMetadata>
{
    internal static class Errors
    {
        public static readonly DomainError BookNotFound = new("UpdateBookMetadata.NotFound", "The specified book does not exist.");
        public static readonly DomainError ConcurrencyConflict = CommonErrors.Database.ConcurrencyConflict;
        public static readonly DomainError DatabaseError = CommonErrors.Database.SaveFailed;
        public static readonly DomainError TitleExists = new("UpdateBookMetadata.TitleExists", "A book with this title already exists in this story.");
    }

    /// <summary>
    /// Request body model for updating book metadata.
    /// </summary>
    internal sealed record UpdateBookMetadataBody(
        [property: Required(ErrorMessage = "Title is required.")]
        [property: StringLength(200, MinimumLength = 1, ErrorMessage = "Title must be between 1 and 200 characters.")]
        [property: NoHarmfulContent]
        string Title,

        [property: StringLength(2000, ErrorMessage = "Description must be 2000 characters or less.")]
        [property: NoExcessiveWhitespace(5)]
        [property: NoHarmfulContent]
        string? Description = null
    );

    /// <summary>
    /// Response model for updating book metadata.
    /// </summary>
    internal sealed record UpdateBookMetadataResponse(
        Ulid BookId,
        string Title,
        string? Description,
        DateTime UpdatedAt
    );

    internal sealed record UpdateBookMetadataQuery(
        [property: StringLength(50, ErrorMessage = "Fields must be 50 characters or less.")]
        [property: ShapesType<UpdateBookMetadataResponse>]
        string Fields = ""
    ) : IDataShapingSupport;

    public async Task<Result<UpdateBookMetadataResponse>> HandleAsync(
        Ulid id,
        UpdateBookMetadataBody body,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken cancellationToken = default)
    {
        // Authorize book access
        Result<AuthorizationService.BookAuthorizationResult> authResult = await authorizationService.AuthorizeBookAccessAsync(
            id, claimsPrincipal, StoryAccessLevel.Edit, cancellationToken: cancellationToken);
        if (authResult.IsFailure)
        {
            return authResult.DomainError;
        }


        Book book = authResult.Value.Book;
        string sanitizedTitle = InputSanitizationService.SanitizeTitle(body.Title);
        string sanitizedDescription = InputSanitizationService.SanitizeDescription(body.Description);

        // Ensure current user is in Authors
        Author currentAuthor = authResult.Value.Author;
        if (!book.Authors.Any(a => a.Id == currentAuthor.Id))
        {
            book.Authors.Add(currentAuthor);
        }

        // Check for duplicate title within the same story
        if (book.Title != sanitizedTitle)
        {
            bool titleExists = await context.Books.AnyAsync(b => b.StoryId == book.StoryId && b.Title == sanitizedTitle && b.Id != id, cancellationToken);
            if (titleExists)
            {

                return Errors.TitleExists;
            }

        }

        book.Title = sanitizedTitle;
        book.Description = sanitizedDescription;
        book.UpdatedAt = DateTime.UtcNow;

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

        return new UpdateBookMetadataResponse(
            book.Id,
            book.Title,
            book.Description,
            book.UpdatedAt
        );
    }

    public static string EndpointName => nameof(UpdateBookMetadata);

    internal sealed class Endpoint : IEndpoint
    {
        public string Name => EndpointName;

        public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder builder)
        {
            return builder.MapPut("books/{id:ulid}", static async (
                [FromRoute] Ulid id,
                [AsParameters] UpdateBookMetadataQuery query,
                [FromBody] UpdateBookMetadataBody body,
                UpdateBookMetadata useCase,
                LinkService linker,
                ClaimsPrincipal claimsPrincipal,
                CancellationToken cancellationToken) =>
            {
                Result<UpdateBookMetadataResponse> result = await useCase.HandleAsync(id, body, claimsPrincipal, cancellationToken);
                return result
                    .WithLinks(linker, GetOwnBookContent.EndpointName, values: [new KeyValuePair<string, string?>("id", id.ToString())])
                    .ToOkResult(query);
            })
            .WithSummary("Update Book Metadata")
            .WithDescription("Updates a book's title, description, and author notes. Only the story owner or authorized collaborators can update book metadata. Requires authentication and appropriate permissions.")
            .WithTags(ApiTags.Books)
            .RequireAuthorization("author")
            .WithStandardResponses()
            .Produces<Linked<UpdateBookMetadataResponse>>()
            .Accepts<UpdateBookMetadataBody>(MediaTypeNames.Application.Json);
        }
    }
}
