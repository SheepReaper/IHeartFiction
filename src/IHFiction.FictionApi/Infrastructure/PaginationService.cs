using IHFiction.SharedKernel.DataShaping;
using IHFiction.SharedKernel.Pagination;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.Options;

namespace IHFiction.FictionApi.Infrastructure;

/// <summary>
/// Centralized service for handling pagination logic across list endpoints.
/// Uses dependency injection with configuration options to eliminate parameter normalization.
/// Focuses solely on pagination concerns with sorting handled separately by SortingService.
/// </summary>
/// <remarks>
/// Initializes a new instance of the PaginationService with configuration options.
/// </remarks>
/// <param name="options">Pagination configuration options</param>
internal sealed class PaginationService(IOptions<PaginationOptions> options) : IPaginationService
{
    private readonly PaginationOptions _options = options.Value;


    /// <summary>
    /// Creates a pagination request with defaults applied from configuration.
    /// Validates page and page size parameters against configured limits.
    /// </summary>
    /// <param name="page">Requested page number (null uses default)</param>
    /// <param name="pageSize">Requested page size (null uses default)</param>
    /// <param name="configureOptions">Optional configuration override</param>
    /// <returns>Validated pagination request</returns>
    public PaginationParams CreatePaginationRequest(
        int? page = null,
        int? pageSize = null,
        Action<PaginationOptions>? configureOptions = null)
    {
        // Apply configuration overrides if provided
        PaginationOptions pOptions = new()

        {
            DefaultPage = _options.DefaultPage,
            DefaultPageSize = _options.DefaultPageSize,
            MaxPageSize = _options.MaxPageSize
        };

        configureOptions?.Invoke(pOptions);

        int boundPage = Math.Clamp(page ?? pOptions.DefaultPage, 1, int.MaxValue);
        int boundPageSize = Math.Clamp(pageSize ?? pOptions.DefaultPageSize, 1, pOptions.MaxPageSize);

        // Validate against maximum page size
        return pageSize > pOptions.MaxPageSize
            ? throw new ArgumentException($"Page size {pageSize} exceeds maximum allowed size of {pOptions.MaxPageSize}.")
            : new PaginationParams(boundPage, boundPageSize);
    }

    /// <summary>
    /// Executes a paginated query and returns results with pagination metadata.
    /// Assumes sorting has already been applied to the query by SortingService.
    /// </summary>
    /// <typeparam name="TSource">The type of items in the query</typeparam>
    /// <param name="query">The queryable to paginate (should already be sorted)</param>
    /// <param name="pagination">Pagination parameters</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Paginated result with metadata</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S6966:Awaitable method should be used", Justification = "CountAsync is only called for async providers")]
    public async Task<PagedCollection<TSource>> ExecutePagedQueryAsync<TSource>(
        IQueryable<TSource> query,
        IPaginationSupport? pagination = null,
        CancellationToken cancellationToken = default)
    {
        pagination ??= new PaginationParams();

        // Get total count before pagination
        // Use Count() for in-memory queries (LINQ-to-Objects), CountAsync() for EF Core queries
        int totalCount = query.Provider is IAsyncQueryProvider
            ? await query.CountAsync(cancellationToken)
            : query.Count();

        // Clamp requested dimensions

        int pageSize = Math.Clamp(pagination.PageSize, 1, _options.MaxPageSize);

        // calculate the last page number based of the total count and page size
        int lastPageIndex = totalCount / pageSize;

        int page = Math.Clamp(pagination.Page, 1, lastPageIndex + 1);

        if (pagination is IDataShapingSupport { Fields: { Length: > 0 } fields })
        {
            query = query.ShapeProjection(fields);
        }

        IQueryable<TSource> pagedQuery = query.Skip((page - 1) * pageSize).Take(pageSize);

        List<TSource> items = pagedQuery.Provider is IAsyncQueryProvider
            ? await pagedQuery.ToListAsync(cancellationToken)
            : [.. pagedQuery];

        return new PagedCollection<TSource>(
            Data: items.AsQueryable(),
            TotalCount: totalCount,
            CurrentPage: page,
            PageSize: pageSize);
    }
}

/// <summary>
/// Represents pagination parameters with defaults applied via configuration.
/// All properties are non-nullable since defaults are handled by PaginationOptions.
/// </summary>
internal record PaginationParams(
    int Page = 1,
    int PageSize = 50,
    string Fields = "") : IPaginationSupport, IDataShapingSupport;
