using IHFiction.Data.Authors.Domain;
using IHFiction.Data.Contexts;
using IHFiction.Data.Searching.Domain;
using IHFiction.Data.Stories.Domain;
using IHFiction.FictionApi.Features.Discovery;
using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedKernel.Pagination;

using Microsoft.EntityFrameworkCore;

namespace IHFiction.UnitTests.Features.Discovery;

public sealed class ResolveTagLandingTests
{
    [Fact]
    public async Task HandleAsync_SynonymAndFormattingAlias_ReturnsCanonicalRouteAndFamily()
    {
        await using FictionDbContext context = CreateContext();
        CanonicalTag canonical = Tag.CreateCanonical("Universe", null, "Kantai Collection");
        SynonymTag synonym = Tag.CreateSynonym(canonical, "universe", null, "Kancolle");
        context.AddRange(canonical, synonym);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        Result<ResolveTagLanding.ResolveTagLandingResponse> result = await new ResolveTagLanding(context).HandleAsync(
            "UNIVERSE:kancolle",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("universe:kantai-collection", result.Value.CanonicalSpec);
        ResolveTagLanding.ResolvedTagItem tag = Assert.Single(result.Value.Tags);
        Assert.Equal(canonical.Id, tag.TagId);
        Assert.Contains(canonical.Id, tag.FamilyTagIds);
        Assert.Contains(synonym.Id, tag.FamilyTagIds);
    }

    [Fact]
    public async Task HandleAsync_AmbiguousValueOnlyTag_ReturnsConflict()
    {
        await using FictionDbContext context = CreateContext();
        context.AddRange(
            Tag.CreateCanonical("genre", null, "Drama"),
            Tag.CreateCanonical("trope", null, "Drama"));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        Result<ResolveTagLanding.ResolveTagLandingResponse> result = await new ResolveTagLanding(context).HandleAsync(
            "drama",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(ResolveTagLanding.Errors.Conflict.Code, result.DomainError.Code);
        Assert.Contains("/tags/genre:drama", result.DomainError.Description);
        Assert.Contains("/tags/trope:drama", result.DomainError.Description);
    }

    [Fact]
    public async Task HandleAsync_StoryAttachedToSynonym_IsIncludedInCanonicalStoryCount()
    {
        await using FictionDbContext context = CreateContext();
        CanonicalTag canonical = Tag.CreateCanonical("universe", null, "Kantai Collection");
        SynonymTag synonym = Tag.CreateSynonym(canonical, "universe", null, "Kancolle");
        Author author = new() { Id = Ulid.NewUlid(), UserId = Guid.NewGuid(), Name = "Author" };
        Story story = new()

        {
            Title = "Synonym Story",
            Description = "Published",
            Owner = author,
            OwnerId = author.Id,
            PublishedAt = DateTime.UtcNow
        };
        story.Tags.Add(synonym);
        context.AddRange(canonical, synonym, author, story);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        Result<ResolveTagLanding.ResolveTagLandingResponse> result = await new ResolveTagLanding(context).HandleAsync(
            "universe:kantai-collection",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.StoryCount);

        story.Tags.Add(canonical);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        Result<PagedCollection<ListTags.ListTagsItem>> listed = await new ListTags(context, new IHFiction.FictionApi.Infrastructure.PaginationService(
            Microsoft.Extensions.Options.Options.Create(new IHFiction.FictionApi.Infrastructure.PaginationOptions())))
            .HandleAsync(new ListTags.ListTagsQuery(), TestContext.Current.CancellationToken);
        Assert.True(listed.IsSuccess);
        Assert.Equal(1, Assert.Single(listed.Value.Data).StoryCount);
    }

    [Fact]
    public async Task HandleAsync_IdRoute_ResolvesNonAsciiTag()
    {
        await using FictionDbContext context = CreateContext();
        CanonicalTag tag = Tag.CreateCanonical("fandom", null, "Pokémon");
        context.Add(tag);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        Result<ResolveTagLanding.ResolveTagLandingResponse> result = await new ResolveTagLanding(context).HandleAsync(
            $"id:{tag.Id}",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal($"id:{tag.Id.ToString().ToLowerInvariant()}", result.Value.CanonicalSpec);
    }

    private static FictionDbContext CreateContext()
    {
        DbContextOptions<FictionDbContext> options = new DbContextOptionsBuilder<FictionDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new FictionDbContext(options);
    }
}
