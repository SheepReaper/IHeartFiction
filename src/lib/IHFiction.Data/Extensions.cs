using IHFiction.Data.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace IHFiction.Data;

public static class Extensions
{
    extension(DbContextOptionsBuilder options)
    {
        public DbContextOptionsBuilder WithDefaultInterceptors(TimeProvider? dateTime = null)
        {
            ArgumentNullException.ThrowIfNull(options);

            dateTime ??= TimeProvider.System;

            return options.AddInterceptors(
                new SoftDeleteInterceptor(dateTime),
                new UpdatedAtInterceptor(dateTime),
                new CreatedAtInterceptor(dateTime)
            );
        }
    }

}