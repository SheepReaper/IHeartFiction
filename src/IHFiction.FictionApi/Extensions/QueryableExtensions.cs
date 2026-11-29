using System.Linq.Dynamic.Core;
using System.Linq.Expressions;

using IHFiction.SharedKernel.DataShaping;
using IHFiction.SharedKernel.Sorting;

using Microsoft.EntityFrameworkCore;

namespace IHFiction.FictionApi.Extensions;

internal static class QueryableExtensions
{
    extension<T>(Expression<Func<T, string?>> expression)
    {
        public Expression RebindParameter(ParameterExpression newParameter)
        {
            ArgumentNullException.ThrowIfNull(expression);

            ParameterRebinder visitor = new(expression.Parameters[0], newParameter);

            return visitor.Visit(expression.Body);
        }
    }


    private sealed class ParameterRebinder(ParameterExpression oldParameter, ParameterExpression newParameter) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node)
        {
            return node == oldParameter ? newParameter : base.VisitParameter(node);
        }
    }

    extension<T>(IQueryable<T> query)
    {
        public Task<T?> FirstOrDefaultShapedAsync(
        IDataShapingSupport? shaping,
        CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(query);

            return query.ShapeProjection(shaping).FirstOrDefaultAsync(cancellationToken);
        }

        public IQueryable<T> ApplySort(
            ISortingSupport sort,
            string defaultOrderBy = "Id")
        {
            return ApplySort(query, sort, SortMappingRegistry.GetMappings<T>(), defaultOrderBy);
        }


        public IQueryable<T> ApplySort(
            ISortingSupport sort,
            SortMapping[] mappings,
            string defaultOrderBy = "Id")
        {
            ArgumentNullException.ThrowIfNull(sort);


            return ApplySort(query, sort.Sort, mappings, defaultOrderBy);
        }

        public IQueryable<T> ApplySort(
            string? sort,
            SortMapping[] mappings,
            string defaultOrderBy = "Id")
        {
            if (string.IsNullOrWhiteSpace(sort))
            {
                return query.OrderBy(defaultOrderBy);
            }

            string[] sortFields = [.. sort.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

            List<string> orderByParts = [];

            foreach (string field in sortFields)
            {
                (string? sortField, bool isDescending) = ParseSortField(field);

                SortMapping mapping = mappings.First(m =>
                    m.SortField.Equals(sortField, StringComparison.OrdinalIgnoreCase));

                string direction = (isDescending, mapping.Reverse) switch
                {
                    (false, false) => "ASC",
                    (false, true) => "DESC",
                    (true, false) => "DESC",
                    (true, true) => "ASC"
                };

                orderByParts.Add($"{mapping.PropertyName} {direction}");
            }

            string orderBy = string.Join(',', orderByParts);

            return query.OrderBy(orderBy);
        }
    }

    extension<TSource>(IQueryable<TSource> query)
    {
        public IQueryable<TSource> ApplySort<TSortModel>(
        ISortingSupport sort,
        string defaultOrderBy = "Id")
        {
            return ApplySort(query, sort, SortMappingRegistry.GetMappings<TSortModel>(), defaultOrderBy);
        }
    }


    private static (string SortField, bool IsDescending) ParseSortField(string field)
    {
        string[] parts = field.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string sortField = parts[0];
        bool isDescending = parts.Length > 1 && parts[1].Equals("desc", StringComparison.OrdinalIgnoreCase);

        return (sortField, isDescending);
    }
}