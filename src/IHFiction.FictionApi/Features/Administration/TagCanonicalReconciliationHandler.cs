#pragma warning disable CA1515 // Wolverine discovers public message handlers.

using IHFiction.Data.Contexts;
using IHFiction.Data.Searching.Domain;
using IHFiction.Data.Stories.Domain;
using IHFiction.FictionApi.Features.Authoring;

using Microsoft.EntityFrameworkCore;

namespace IHFiction.FictionApi.Features.Administration;

public sealed class TagCanonicalReconciliationHandler(FictionDbContext context)
{
    public async Task Handle(TagCreatedRequested message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        Tag? createdTag = await context.Tags
            .Include(tag => tag.Works)
            .FirstOrDefaultAsync(tag => tag.Id == message.TagId, cancellationToken);

        if (createdTag is null)
        {
            return;
        }

        if (createdTag is SynonymTag)
        {
            return;
        }

        List<CanonicalTag> candidateTags = await context.Tags.OfType<CanonicalTag>()
            .Where(tag => tag.Id != createdTag.Id && tag.NormalizedKey == createdTag.NormalizedKey)
            .Include(tag => tag.Synonyms)
            .Include(tag => tag.Works)
            .OrderBy(tag => tag.CreatedAt)
            .ThenBy(tag => tag.Id)
            .ToListAsync(cancellationToken);

        List<CanonicalTag> duplicates = [.. candidateTags];

        if (duplicates.Count == 0)
        {
            return;
        }

        CanonicalTag canonicalTag = duplicates
            .Append((CanonicalTag)createdTag)
            .OrderBy(tag => tag.CreatedAt)
            .ThenBy(tag => tag.Id)
            .First();

        foreach (CanonicalTag? duplicateTag in duplicates.Append((CanonicalTag)createdTag).Where(tag => tag.Id != canonicalTag.Id).ToArray())
        {
            foreach (Work? work in duplicateTag.Works.ToArray())
            {
                if (!canonicalTag.Works.Any(candidate => candidate.Id == work.Id))
                {
                    canonicalTag.Works.Add(work);
                }

                work.Tags.Remove(duplicateTag);
            }

            foreach (SynonymTag synonym in duplicateTag.Synonyms)
            {
                synonym.CanonicalTag = canonicalTag;
                synonym.CanonicalTagId = canonicalTag.Id;
            }

            string category = duplicateTag.Category;
            string? subcategory = duplicateTag.Subcategory;
            string value = duplicateTag.Value;

            await context.SaveChangesAsync(cancellationToken);
            context.Tags.Remove(duplicateTag);
            await context.SaveChangesAsync(cancellationToken);
            context.Tags.Add(Tag.CreateSynonym(canonicalTag, category, subcategory, value));
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
