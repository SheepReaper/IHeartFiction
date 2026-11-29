using System.Net;
using System.Text.Json;

using IHFiction.Data.Authors.Domain;
using IHFiction.Data.Contexts;
using IHFiction.Data.Stories.Domain;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IHFiction.IntegrationTests.Features.Discovery;

public sealed class PublishedChapterOrderingTests(IntegrationTestWebAppFactory factory) : IConfigureServices<PublishedChapterOrderingTests>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChapterList_UsesNarrativeOrderAndStableIdTies(bool tiedPositions)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        using IServiceScope scope = factory.Services.CreateScope();
        FictionDbContext context = scope.ServiceProvider.GetRequiredKeyedService<FictionDbContext>(nameof(PublishedChapterOrderingTests));
        await context.Database.MigrateAsync(cancellationToken);
        Author author = new() { Name = "Chapter Author", UserId = Guid.NewGuid(), Profile = new Profile { Bio = "Test" } };
        Story story = new() { Title = "Chapter ordering", Description = "Test", Owner = author, OwnerId = author.Id, PublishedAt = DateTime.UtcNow };
        story.Authors.Add(author);
        Story other = new() { Title = "Other story", Description = "Test", Owner = author, OwnerId = author.Id, PublishedAt = DateTime.UtcNow };
        Story draft = new() { Title = "Draft story", Description = "Test", Owner = author, OwnerId = author.Id };
        Chapter first = Chapter(story, 0, DateTime.UtcNow.AddDays(-1));
        Chapter second = Chapter(story, tiedPositions ? 0 : 1, DateTime.UtcNow.AddDays(-2));
        // Assign IDs explicitly so ties cannot follow insertion or publication order.
        Ulid[] ids = [.. new[] { Ulid.NewUlid(), Ulid.NewUlid() }.Order()];
        first.Id = ids[0];
        second.Id = ids[1];
        context.AddRange(second, first, Chapter(story, 0, null), Chapter(other, 0, DateTime.UtcNow), Chapter(draft, 0, DateTime.UtcNow));
        await context.SaveChangesAsync(cancellationToken);

        await using WebApplicationFactory<Program> app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped(provider => provider.GetRequiredKeyedService<FictionDbContext>(nameof(PublishedChapterOrderingTests)))));
        using HttpClient client = app.CreateClient();
        string path = $"/stories/{story.Id}/chapters";
        using JsonDocument list = await ReadAsync(path);
        JsonElement[] items = [.. list.RootElement.GetProperty("data").EnumerateArray()];
        string[] expectedIds = [first.Id.ToString(), second.Id.ToString()];
        Assert.Equal(expectedIds, items.Select(item => item.GetProperty("chapterId").GetString()));
        Assert.Equal(2, list.RootElement.GetProperty("totalCount").GetInt32());
        foreach (JsonElement item in items)
        {
            JsonElement[] itemLinks = [.. item.GetProperty("links").EnumerateArray()];
            Assert.Equal(new[] { "content", "self", "story" }, itemLinks.Select(l => l.GetProperty("rel").GetString()).Order());
            JsonElement link = Assert.Single(itemLinks, l => l.GetProperty("rel").GetString() == "content");
            Assert.EndsWith($"/chapters/{item.GetProperty("chapterId").GetString()}/content", link.GetProperty("href").GetString());
        }
        using JsonDocument shaped = await ReadAsync(path + "?Fields=chapterId,title");
        Assert.Equal(expectedIds, shaped.RootElement.GetProperty("data").EnumerateArray().Select(item => item.GetProperty("chapterId").GetString()));
        Assert.All(shaped.RootElement.GetProperty("data").EnumerateArray(), item => Assert.False(item.TryGetProperty("publishedAt", out _)));
        using JsonDocument repeated = await ReadAsync(path);
        Assert.Equal(expectedIds, repeated.RootElement.GetProperty("data").EnumerateArray().Select(item => item.GetProperty("chapterId").GetString()));
        if (!tiedPositions)
        {
            using JsonDocument detail = await ReadAsync($"/stories/{story.Id}");
            Assert.Equal(expectedIds, detail.RootElement.GetProperty("chapters").EnumerateArray().Select(item => item.GetProperty("id").GetString()));
            using JsonDocument meta = await ReadAsync($"/works/{story.Id}/meta");
            Assert.Equal(expectedIds, meta.RootElement.GetProperty("readableChildren").EnumerateArray().Select(item => item.GetProperty("id").GetString()));
        }
        foreach ((Ulid id, string? code) in new[] { (draft.Id, "ListStoryChapters.StoryNotPublished"), (Ulid.NewUlid(), "ListStoryChapters.StoryNotFound") })
        {
            using HttpResponseMessage response = await client.GetAsync($"/stories/{id}/chapters", cancellationToken);
            Assert.False(response.IsSuccessStatusCode);
            using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            Assert.Equal(code, problem.RootElement.GetProperty("domainError").GetProperty("code").GetString());
        }

        async Task<JsonDocument> ReadAsync(string url)
        {
            using HttpResponseMessage response = await client.GetAsync(url, cancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        }
    }

    private static Chapter Chapter(Story story, int order, DateTime? publishedAt)
    {
        return new()
        {
            Story = story,
            StoryId = story.Id,
            Owner = story.Owner,
            OwnerId = story.OwnerId,
            Title = $"Chapter {order}",
            Order = order,
            PublishedAt = publishedAt
        };
    }


    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "xUnit1013:Public method should be marked as test", Justification = "Implements IConfigureServices<T>.")]
    public static void ConfigureServices(IServiceCollection services)
    {
        services.AddKeyedTestFictionDbContext<PublishedChapterOrderingTests>(configurePendingModelWarning: false);
    }

}
