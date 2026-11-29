using IHFiction.SharedKernel.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace IHFiction.Data.Infrastructure;

public sealed class UpdatedAtInterceptor(TimeProvider dt) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);


        if (eventData.Context is null)
        {
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        IEnumerable<EntityEntry<IUpdatedAt>> newEntries = eventData
            .Context
            .ChangeTracker
            .Entries<IUpdatedAt>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified);

        foreach (EntityEntry<IUpdatedAt>? entry in newEntries)
        {
            entry.Entity.UpdatedAt = dt.GetUtcNow().UtcDateTime;
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
