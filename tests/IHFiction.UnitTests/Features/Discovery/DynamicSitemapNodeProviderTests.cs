using IHFiction.Data.Authors.Domain;
using IHFiction.Data.Contexts;
using IHFiction.Data.Searching.Domain;
using IHFiction.Data.Stories.Domain;
using IHFiction.SharedWeb.Features.Discovery;

using Microsoft.EntityFrameworkCore;

using Sidio.Sitemap.Core;

namespace IHFiction.UnitTests.Features.Discovery;

public sealed class DynamicSitemapNodeProviderTests
{
    [Fact]
    public async Task GetNodes_IncludesActiveCanonicalTagsWithPublishedStories()
    {
        await using FictionDbContext context = CreateContext();
        Author author = new() { Id = Ulid.NewUlid(), UserId = Guid.NewGuid(), Name = "Sitemap Author" };
        CanonicalTag activeTag = Tag.CreateCanonical("genre", null, "Fantasy");
        CanonicalTag activeSynonymParent = Tag.CreateCanonical("universe", null, "Kantai Collection");
        SynonymTag activeSynonym = Tag.CreateSynonym(activeSynonymParent, "universe", null, "Kancolle");
        CanonicalTag inactiveTag = Tag.CreateCanonical("genre", null, "Horror");

        Story story1 = new()

        {
            Title = "Fantasy Adventure",
            Description = "Published story",
            Owner = author,
            OwnerId = author.Id,
            PublishedAt = DateTime.UtcNow
        };
        story1.Authors.Add(author);
        story1.Tags.Add(activeTag);

        Story story2 = new()

        {
            Title = "Fleet Adventure",
            Description = "Story with synonym tag",
            Owner = author,
            OwnerId = author.Id,
            PublishedAt = DateTime.UtcNow
        };
        story2.Tags.Add(activeSynonym);

        context.AddRange(author, activeTag, activeSynonymParent, activeSynonym, inactiveTag, story1, story2);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        DynamicSitemapNodeProvider provider = new(context);
        List<SitemapNode> nodes = [.. provider.GetNodes()];

        Assert.Contains(nodes, static n => n.Url == "/stories");
        Assert.Contains(nodes, static n => n.Url == "/authors");
        Assert.Contains(nodes, static n => n.Url == "/tags");
        Assert.Contains(nodes, static n => n.Url == "/tags/genre:fantasy");
        Assert.Contains(nodes, static n => n.Url == "/tags/universe:kantai-collection");
        Assert.DoesNotContain(nodes, static n => n.Url == "/tags/genre:horror");
    }

    private static FictionDbContext CreateContext()
    {
        DbContextOptions<FictionDbContext> options = new DbContextOptionsBuilder<FictionDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new FictionDbContext(options);
    }
}
