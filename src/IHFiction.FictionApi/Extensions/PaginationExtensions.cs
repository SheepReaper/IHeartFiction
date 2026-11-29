using System.Data;
using System.Dynamic;
using System.Linq.Expressions;

using IHFiction.FictionApi.Infrastructure;
using IHFiction.SharedKernel.DataShaping;
using IHFiction.SharedKernel.Filtering;
using IHFiction.SharedKernel.Infrastructure;
using IHFiction.SharedKernel.Linking;
using IHFiction.SharedKernel.Pagination;
using IHFiction.SharedKernel.Searching;
using IHFiction.SharedKernel.Sorting;

using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace IHFiction.FictionApi.Extensions;

internal static class PaginationExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddPagination(Action<PaginationOptions>? configureOptions = null)
        {
            return AddPagination(services, PaginationOptions.SectionName, configureOptions);
        }


        public IServiceCollection AddPagination(string sectionName, Action<PaginationOptions>? configureOptions = null)
        {
            OptionsBuilder<PaginationOptions> builder = services.AddOptions<PaginationOptions>();

            builder.BindConfiguration(sectionName);

            if (configureOptions is not null)
            {
                builder.Configure(configureOptions);
            }


            services.TryAddSingleton<IPaginationService, PaginationService>();

            return services;
        }
    }

    extension<TResult>(IQueryable<TResult> itemQuery)
    {
        /// <summary>
        /// Converts a PagedResult to a different type using a selector function.
        /// </summary>
        public PagedCollection<TResult> ToPagedResult(
            int totalCount, int page, int pageSize)
        {
            return new PagedCollection<TResult>(
                Data: itemQuery.Skip((page - 1) * pageSize).Take(pageSize),
                TotalCount: totalCount,
                CurrentPage: page,
                PageSize: pageSize);
        }
    }

    extension<T>(Result<PagedCollection<T>> sourceResult)
    {
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "I really do want to swallow exceptions here")]
        public Result<LinkedPagedCollection<T>> WithLinks(
        LinkService linker,
        string endpointName,
        Expression<Func<T, Linked<T>>>? itemMapper = null,
        object? queryParams = null,
        IEnumerable<KeyValuePair<string, string?>>? routeValues = null,
        IEnumerable<LinkItem>? extraCollectionLinks = null)
        {
            if (sourceResult.IsFailure)
            {

                return sourceResult.DomainError;
            }


            try
            {
                LinkedPagedCollection<T> linkValue = WithLinks(
                    (ICollectionPaged<T>)sourceResult.Value,
                    linker,
                    endpointName,
                    itemMapper,
                    queryParams,
                    routeValues,
                    extraCollectionLinks);

                return linkValue;
            }
            catch (Exception)
            {
                return new DomainError("Internal.LinkGenerationFailed", "Failed to generate links.");
            }
        }
    }

    extension<T>(ICollectionPaged<T> pagedCollection) where T : ILinks
    {
        public LinkedPagedCollection<T> WithLinks(
        IEnumerable<LinkItem> collectionLinks,
        Expression<Func<T, Linked<T>>>? itemMapper = null)
        {
            itemMapper ??= static e => new(e, Enumerable.Empty<LinkItem>());
            return new(
                pagedCollection.Data.Select(itemMapper),
                pagedCollection.TotalCount,
                pagedCollection.CurrentPage,
                pagedCollection.PageSize,
                collectionLinks);
        }
    }


    public static LinkedPagedCollection<T> WithLinks<TUseCase, T>(
        this ICollectionPaged<T> pagedCollection,
        LinkService linker,
        Expression<Func<T, Linked<T>>>? itemMapper = null,
        object? queryParams = null,
        IEnumerable<KeyValuePair<string, string?>>? routeValues = null,
        IEnumerable<LinkItem>? extraCollectionLinks = null) where TUseCase : INameEndpoint<TUseCase>
    {
        return WithLinks(pagedCollection, linker, TUseCase.EndpointName, itemMapper, queryParams, routeValues, extraCollectionLinks);
    }

    extension<T>(IDomainResult<T> sourceResult)
    {
        // public static Linked<T> WithLinks<T>(
        //     this T sourceItem,
        //     IEnumerable<LinkItem> links
        // ) => new(sourceItem, links);


        public Result<Linked<T>> WithLinks(
            IEnumerable<LinkItem>? links = null
        )
        {
            return sourceResult.IsFailure
                ? sourceResult.DomainError!
                : new Linked<T>(sourceResult.Value, links ?? []);
        }

        public Result<Linked<T>> WithLinks(
            Func<T, IEnumerable<LinkItem>> linksFactory
        )
        {
            return sourceResult.IsFailure
                ? sourceResult.DomainError!
                : new Linked<T>(sourceResult.Value, linksFactory(sourceResult.Value));
        }

        public Result<Linked<T>> WithLinks(
            LinkService linker,
            string endpointName,
            string rel = "self",
            string? method = null,
            IEnumerable<KeyValuePair<string, string?>>? values = null
        )
        {
            return sourceResult.WithLinks([
                linker.Create(endpointName, rel, method, values)
            ]);
        }
    }

    extension<T>(ICollectionPaged<T> pagedCollection)
    {
        public LinkedPagedCollection<T> WithLinks(
        LinkService linker,
        string endpointName,
        Expression<Func<T, Linked<T>>>? itemMapper = null,
        object? queryParams = null,
        IEnumerable<KeyValuePair<string, string?>>? routeValues = null,
        IEnumerable<LinkItem>? extraCollectionLinks = null)
        {
            itemMapper ??= static e => new(e, Enumerable.Empty<LinkItem>());

            ExpandoObject valuesObj = new();
            IDictionary<string, object?> values = valuesObj;

            if (routeValues is not null)
            {

                foreach (KeyValuePair<string, string?> routeValue in routeValues)
                {
                    values.Add(routeValue.Key, routeValue.Value);
                }
            }


            values.Add(nameof(IPaginationSupport.Page), pagedCollection.CurrentPage);
            values.Add(nameof(IPaginationSupport.PageSize), pagedCollection.PageSize);

            if (queryParams is IFilterSupport f)
            {
                values.Add(nameof(IFilterSupport.Filter), f.Filter);
            }

            if (queryParams is ISearchSupport se)
            {
                values.Add(ISearchSupport.QueryParameterName, se.Search);
            }

            if (queryParams is ISortingSupport so)
            {
                values.Add(nameof(ISortingSupport.Sort), so.Sort);
            }

            if (queryParams is IDataShapingSupport shaping)
            {
                values.TryAdd(nameof(IDataShapingSupport.Fields), shaping.Fields);
            }


            List<LinkItem> links = [linker.Create(endpointName, "self", values: values.Select(static e => new KeyValuePair<string, string?>(e.Key, e.Value?.ToString())))];

            if (pagedCollection.PageSize * pagedCollection.CurrentPage < pagedCollection.TotalCount)
            {
                values[nameof(IPaginationSupport.Page)] = pagedCollection.CurrentPage + 1;

                links.Add(linker.Create(endpointName, "next-page", values: values.Select(static e => new KeyValuePair<string, string?>(e.Key, e.Value?.ToString()))));
            }

            if (pagedCollection.CurrentPage > 1)
            {
                values[nameof(IPaginationSupport.Page)] = pagedCollection.CurrentPage - 1;

                links.Add(linker.Create(endpointName, "previous-page", values: values.Select(static e => new KeyValuePair<string, string?>(e.Key, e.Value?.ToString()))));
            }

            if (extraCollectionLinks is not null)
            {
                links.AddRange(extraCollectionLinks);
            }


            return new(
                pagedCollection.Data.Select(itemMapper),
                pagedCollection.TotalCount,
                pagedCollection.CurrentPage,
                pagedCollection.PageSize,
                links);
        }
    }

    extension(ExpandoObject source)
    {
        public ExpandoObject Clone()
        {
            ExpandoObject target = new();
            IDictionary<string, object?> original = source;
            IDictionary<string, object?> clone = target;

            foreach (KeyValuePair<string, object?> kvp in original)
            {

                clone.Add(kvp);
            }


            return target;
        }
    }

}
