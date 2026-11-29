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

using MongoDB.Driver;

using Error = IHFiction.SharedKernel.Infrastructure.DomainError;

namespace IHFiction.FictionApi.Features.Authoring;

internal sealed class CreateStory(
    FictionDbContext context,
    IMongoCollection<WorkBody> workBodies,
    AuthorizationService authorizationService) : IUseCase, INameEndpoint<CreateStory>
{
    internal static class Errors
    {
        // Use common errors for infrastructure concerns
        public static readonly Error AuthorNotFound = CommonErrors.Author.NotRegistered;
        public static readonly Error DatabaseError = CommonErrors.Database.SaveFailed;

        // Keep business logic errors specific to this use case
        public static readonly Error TitleExists = new("CreateStory.TitleExists", "A story with this title already exists for this author.");
    }

    /// <summary>
    /// Request model for creating a new story.
    /// </summary>
    /// <param name="Title">The title of the story</param>
    /// <param name="Description">A detailed description of the story</param>
    /// <param name="StoryType">The physical structure of the story</param>
    /// <param name="CompletionStatus">Whether the story is in progress or complete</param>
    internal sealed record CreateStoryBody(
        [property: Required(ErrorMessage = "Title is required.")]
        [property: StringLength(200, MinimumLength = 1, ErrorMessage = "Title must be between 1 and 200 characters.")]
        [property: NoExcessiveWhitespace(3)]
        [property: NoHarmfulContent]
        string? Title = null,

        [property: Required(ErrorMessage = "Description is required.")]
        [property: StringLength(2000, MinimumLength = 10, ErrorMessage = "Description must be between 10 and 2000 characters.")]
        [property: NoExcessiveWhitespace(5)]
        [property: NoHarmfulContent]
        string? Description = null,

        [property: Required(ErrorMessage = "StoryType is required.")]
        [property: AllowedValues([StoryType.SingleBody, StoryType.MultiChapter, StoryType.MultiBook], ErrorMessage = "Invalid value for StoryType.")]
        string? StoryType = StoryType.SingleBody,

        [property: Required(ErrorMessage = "Completion status is required.")]
        [property: RegularExpression("^(InProgress|Complete)$", ErrorMessage = "Completion status must be InProgress or Complete.")]
        string? CompletionStatus = nameof(StoryCompletionStatus.InProgress)
    );

    internal sealed record CreateStoryQuery(
        [property: StringLength(50, ErrorMessage = "Fields must be 50 characters or less.")]
        [property: ShapesType<CreateStoryResponse>]
        string Fields = ""
    ) : IDataShapingSupport;

    /// <summary>
    /// Response model for creating a new story.
    /// </summary>
    /// <param name="Id">Unique identifier for the created story</param>
    /// <param name="Title">Title of the created story</param>
    /// <param name="Description">Description of the created story</param>
    /// <param name="CompletionStatus">Completion status of the created story</param>
    /// <param name="UpdatedAt">When the story was created/last updated</param>
    /// <param name="OwnerId">Unique identifier of the story owner</param>
    /// <param name="OwnerName">Display name of the story owner</param>
    internal sealed record CreateStoryResponse(
        Ulid Id,
        string Title,
        string Description,
        string CompletionStatus,
        DateTime UpdatedAt,
        Ulid OwnerId,
        string OwnerName);

    public async Task<Result<CreateStoryResponse>> HandleAsync(
        CreateStoryBody body,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken cancellationToken = default)
    {
        // Get the current author using the centralized authorization service
        Result<Author> authorResult = await authorizationService.GetCurrentAuthorAsync(claimsPrincipal, cancellationToken);
        if (authorResult.IsFailure)
        {
            return authorResult.DomainError;
        }


        Author author = authorResult.Value;

        // Sanitize input using the centralized service
        string sanitizedTitle = InputSanitizationService.SanitizeTitle(body.Title);
        string sanitizedDescription = InputSanitizationService.SanitizeDescription(body.Description);

        // Check if author already has a story with this title
        Story? existingStory = await context.Stories
            .Where(s => s.OwnerId == author.Id && s.Title == sanitizedTitle)
            .FirstOrDefaultAsync(cancellationToken);

        if (existingStory is not null)
        {

            return Errors.TitleExists;
        }

        // Create the new story

        Story story = new()

        {
            Title = sanitizedTitle,
            Description = sanitizedDescription,
            CompletionStatus = Enum.Parse<StoryCompletionStatus>(body.CompletionStatus!, ignoreCase: false),
            Owner = author,
            OwnerId = author.Id
        };

        if (body.StoryType == StoryType.SingleBody)
        {
            WorkBody workBody = new() { Content = string.Empty };
            await workBodies.InsertOneAsync(workBody, cancellationToken: cancellationToken);
            story.WorkBodyId = workBody.Id;
        }

        // Add the author as a collaborator
        story.Authors.Add(author);

        // Save the story - exceptions will be handled by global exception handling
        context.Stories.Add(story);
        await context.SaveChangesAsync(cancellationToken);

        return new CreateStoryResponse(
            story.Id,
            story.Title,
            story.Description,
            story.CompletionStatus.ToString(),
            story.UpdatedAt,
            story.OwnerId,
            author.Name);
    }
    public static string EndpointName => nameof(CreateStory);


    internal sealed class Endpoint : IEndpoint
    {
        public string Name => EndpointName;

        public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder builder)
        {
            return builder.MapPost("stories", async (
                [AsParameters] CreateStoryQuery query,
                [FromBody] CreateStoryBody body,
                CreateStory useCase,
                LinkService linker,
                ClaimsPrincipal claimsPrincipal,
                CancellationToken cancellationToken) =>
            {
                Result<CreateStoryResponse> result = await useCase.HandleAsync(body, claimsPrincipal, cancellationToken);

                return result
                    .WithLinks(created => [
                        linker.Create<GetOwnStoryContent>("self", HttpMethods.Get, [new KeyValuePair<string, string?>("id", created.Id.ToString())])
                    ])
                    .ToCreatedResult($"/stories/{result.Value?.Id}", query);
            })
            .WithSummary("Create Story")
            .WithDescription("Creates a new story with the provided title and description. " +
                "The authenticated user becomes the owner of the story and can manage its content, " +
                "collaborators, and publication status. Requires authentication.")
            .WithTags(ApiTags.Stories)
            .RequireAuthorization("author")
            .WithStandardResponses(notFound: false)
            .Produces<Linked<CreateStoryResponse>>(StatusCodes.Status201Created)
            .Accepts<CreateStoryBody>(MediaTypeNames.Application.Json);
        }
    }
}
