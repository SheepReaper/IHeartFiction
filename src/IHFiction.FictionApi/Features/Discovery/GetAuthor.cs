using System.ComponentModel.DataAnnotations;
using System.Runtime.Serialization;

using IHFiction.Data.Authors.Domain;
using IHFiction.Data.Contexts;
using IHFiction.Data.Stories.Domain;
using IHFiction.FictionApi.Common;
using IHFiction.FictionApi.Extensions;
using IHFiction.FictionApi.Infrastructure;
using IHFiction.SharedKernel.DataShaping;
using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedKernel.Linking;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IHFiction.FictionApi.Features.Discovery;

internal sealed class GetAuthor(FictionDbContext context) : IUseCase, INameEndpoint<GetAuthor>
{
    internal sealed record GetAuthorQuery(
        [property: StringLength(50, ErrorMessage = "Fields must be 50 characters or less.")]
        [property: ShapesType<GetAuthorResponse>]
        [property: DataMember(IsRequired = false)]
        string Fields = ""
    ) : IDataShapingSupport;

    /// <summary>
    /// Represents an author's profile information.
    /// </summary>
    /// <param name="Bio">Author's biography or description</param>
    /// <param name="SocialLinks">Author social links keyed by type</param>
    internal sealed record GaAuthorProfile(string? Bio, IEnumerable<GaAuthorSocialLink> SocialLinks);

    internal sealed record GaAuthorSocialLink(string Type, string Value);

    /// <summary>
    /// Represents a work (story) created by an author.
    /// </summary>
    /// <param name="Id">Unique identifier for the work</param>
    /// <param name="Title">Title of the work</param>
    /// <param name="PublishedAt">When the work was published (null if unpublished)</param>
    /// <param name="ReadCount">Qualified unique readers</param>
    internal sealed record AuthorWorkItem(Ulid Id, string Title, DateTime? PublishedAt, int ReadCount)
    {
        public AuthorWorkItem(Ulid id, string title, DateTime? publishedAt) : this(id, title, publishedAt, 0) { }
    }

    internal sealed record GetAuthorResponse(
        Guid UserId,
        string Name,
        string? AvatarUrl,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        DateTime? DeletedAt,
        GaAuthorProfile Profile,
        IEnumerable<AuthorWorkItem> PublishedStories,
        int TotalStories);

    public async Task<Result<GetAuthorResponse>> HandleAsync(
        Ulid id,
        CancellationToken cancellationToken = default)
    {
        Author? author = await context.Authors
            .Include(a => a.Works)
            .Where(a => a.Id == id)
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if (author is null)
        {
            return CommonErrors.Author.NotFound;
        }


        IEnumerable<AuthorWorkItem> publishedStories = author.Works
            .Where(w => w is Story && w.PublishedAt != null)
            .Select(w => new AuthorWorkItem(w.Id, w.Title, w.PublishedAt, w.ReadCount));

        int totalStories = author.Works.Count(w => w is Story);

        return new GetAuthorResponse(
            author.UserId,
            author.Name,
            GravatarUrlBuilder.BuildAvatarUrl(author.GravatarEmail),
            author.CreatedAt,
            author.UpdatedAt,
            author.DeletedAt,
            new GaAuthorProfile(
                author.Profile.Bio,
                author.Profile.SocialLinks
                    .OrderBy(link => link.Type)
                    .Select(link => new GaAuthorSocialLink(link.Type, link.Value))),
            publishedStories,
            totalStories);
    }

    public static string EndpointName => nameof(GetAuthor);

    internal sealed class Endpoint : IEndpoint
    {
        public string Name => EndpointName;

        public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder builder)
        {
            return builder.MapGet("authors/{id:ulid}", static async (
                [FromRoute] Ulid id,
                [AsParameters] GetAuthorQuery query,
                GetAuthor useCase,
                LinkService linker,
                CancellationToken cancellationToken) =>
            {
                Result<GetAuthorResponse> result = await useCase.HandleAsync(id, cancellationToken);

                IResult okResult = result
                    .WithLinks([
                        linker.Create<GetAuthor>("self", HttpMethods.Get, [new KeyValuePair<string, string?>("id", id.ToString())]),
                        linker.Create<ListPublishedStories>("stories", HttpMethods.Get, [new KeyValuePair<string, string?>(nameof(ListPublishedStories.ListPublishedStoriesQuery.AuthorId), id.ToString())])
                    ])
                    .ToOkResult(query);

                return okResult;
            })
            .WithSummary("Get Author by ID")
            .WithDescription("Retrieves detailed information about a specific author by their unique identifier. " +
                "Returns the author's profile information and a list of their works. " +
                "This is a public endpoint that does not require authentication.")
            .WithTags(ApiTags.Authors)
            .AllowAnonymous()
            .WithStandardResponses(conflict: false, forbidden: false, unauthorized: false)
            .Produces<Linked<GetAuthorResponse>>();
        }
    }
}
