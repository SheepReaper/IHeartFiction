using IHFiction.Data.Authors.Domain;
using IHFiction.Data.Contexts;
using IHFiction.Data.Searching.Domain;
using IHFiction.Data.Stories.Domain;
using IHFiction.SharedKernel.Searching;

using Microsoft.EntityFrameworkCore;

using Sidio.Sitemap.Blazor;
using Sidio.Sitemap.Core;

namespace IHFiction.SharedWeb.Features.Discovery;

public class DynamicSitemapNodeProvider(FictionDbContext db) : ICustomSitemapNodeProvider
{
    public IEnumerable<SitemapNode> GetNodes()
    {
        // Newest published author
        Author? newestAuthor = db.Authors
            .Where(a => a.Works.Any(w => w is Data.Stories.Domain.Story && w.PublishedAt != null))
            .OrderByDescending(a => a.Id)
            .FirstOrDefault();

        if (newestAuthor is not null)
        {
            yield return new SitemapNode("/authors", newestAuthor.UpdatedAt);
        }

        // Newest published story
        Story? newestStory = db.Stories
            .Where(s => s.PublishedAt != null)
            .OrderByDescending(s => s.Id)
            .FirstOrDefault();

        if (newestStory is not null)
        {
            yield return new SitemapNode("/stories", newestStory.UpdatedAt);
        }

        // Authors

        foreach (Author author in db.Authors
            .Include(a => a.Works.Where(w => w is Data.Stories.Domain.Story && w.PublishedAt != null))
            .Where(a => a.Works.Any(w => w is Data.Stories.Domain.Story && w.PublishedAt != null))
            .AsNoTracking())
        {
            yield return new SitemapNode($"/authors/{author.Id}", author.UpdatedAt);

            yield return new SitemapNode($"/authors/{author.Id}/stories", author.Stories.Max(s => s.UpdatedAt));
        }

        // Active Canonical Tags
        List<CanonicalTag> activeTags = [.. db.Tags.OfType<CanonicalTag>()
            .Include(t => t.Works.Where(w => w is Data.Stories.Domain.Story && w.PublishedAt != null))
            .Include(t => t.Synonyms)
                .ThenInclude(s => s.Works.Where(w => w is Data.Stories.Domain.Story && w.PublishedAt != null))
            .Where(t => t.Works.Any(w => w is Data.Stories.Domain.Story && w.PublishedAt != null)
                     || t.Synonyms.Any(s => s.Works.Any(w => w is Data.Stories.Domain.Story && w.PublishedAt != null)))
            .AsNoTracking()];

        if (activeTags.Count > 0)
        {
            List<Work> allTagWorks = [.. activeTags
                .SelectMany(tag => tag.Works.Where(w => w is Data.Stories.Domain.Story && w.PublishedAt != null)
                    .Concat(tag.Synonyms.SelectMany(s => s.Works.Where(w => w is Data.Stories.Domain.Story && w.PublishedAt != null))))];

            if (allTagWorks.Count > 0)
            {
                yield return new SitemapNode("/tags", allTagWorks.Max(w => w.UpdatedAt));
            }

            foreach (CanonicalTag tag in activeTags)
            {
                IEnumerable<Work> works = tag.Works.Where(w => w is Data.Stories.Domain.Story && w.PublishedAt != null)
                    .Concat(tag.Synonyms.SelectMany(s => s.Works.Where(w => w is Data.Stories.Domain.Story && w.PublishedAt != null)));

                string routeToken = TagRouteSpec.CreateRouteToken(tag.Id, tag.Category, tag.Subcategory, tag.Value);
                yield return new SitemapNode(TagRouteSpec.BuildPath(routeToken), works.Max(w => w.UpdatedAt));
            }
        }

        // Stories and Chapters
        foreach (Story? story in db.Stories
            .Include(s => s.Chapters.Where(c => c.PublishedAt != null))
            .Include(s => s.Books.Where(b => b.PublishedAt != null))
                .ThenInclude(b => b.Chapters.Where(c => c.PublishedAt != null))
            .AsNoTracking()
            .Where(s => s.PublishedAt != null))
        {
            yield return new SitemapNode($"/stories/{story.Id}", story.UpdatedAt);

            if (!story.HasChapters && !story.HasBooks && story.HasContent)
            {
                yield return new SitemapNode($"/read/{story.Id}", story.UpdatedAt);
            }

            foreach (Chapter? chapter in story.Chapters.Where(c => c.PublishedAt != null))
            {
                yield return new SitemapNode($"/read/{chapter.Id}", chapter.UpdatedAt);
            }

            foreach (Chapter? chapter in story.Books
                .Where(b => b.PublishedAt != null)
                .SelectMany(b => b.Chapters.Where(c => c.PublishedAt != null)))
            {
                yield return new SitemapNode($"/read/{chapter.Id}", chapter.UpdatedAt);
            }
        }
    }
}
