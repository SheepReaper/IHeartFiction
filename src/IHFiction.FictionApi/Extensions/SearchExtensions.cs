using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reflection;

using IHFiction.FictionApi.Common;
using IHFiction.SharedKernel.Searching;

namespace IHFiction.FictionApi.Extensions;

internal static class SearchExtensions
{
    extension<T>(IQueryable<T> source)
    {
        public IQueryable<T> SearchContains(
    string? searchTerm,
    params Expression<Func<T, string?>>[] selectors)
        {
            return DoSearch(source, searchTerm, selectors, caseInsensitive: false);
        }


        /// <summary>
        /// Applies search filtering to a queryable with multiple field support.
        /// Provides consistent search behavior across different entity types.
        /// </summary>
        public IQueryable<T> SearchIContains(
            string? searchTerm,
            params Expression<Func<T, string?>>[] selectors)
        {
            return DoSearch(source, searchTerm, selectors, caseInsensitive: true);
        }


        public IQueryable<T> SearchIContains(
            ISearchSupport request,
            params Expression<Func<T, string?>>[] selectors)
        {
            return DoSearch(source, request.Search, selectors, caseInsensitive: true);
        }


        [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "string.ToUpper is not generic")]
        [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "string.ToUpper won't be trimmed")]

        private IQueryable<T> DoSearch(
            string? searchTerm,
            Expression<Func<T, string?>>[] selectors,
            bool caseInsensitive)
        {
            if (string.IsNullOrWhiteSpace(searchTerm) || selectors is null || selectors.Length == 0)
            {
                return source;
            }


            string sanitizedSearch = InputSanitizationService.SanitizeSearchQuery(searchTerm);
            if (string.IsNullOrEmpty(sanitizedSearch))
            {

                return source;
            }

            // Parameter for the lambda expression

            ParameterExpression parameter = Expression.Parameter(typeof(T), "x");

            // Build the expression: x => x.Property1.Contains(searchTerm) || x.Property2.Contains(searchTerm) || ...
            Expression? combined = null;

            // Pre-normalize the search term if case-insensitive search is requested
            string term = caseInsensitive ? sanitizedSearch.ToUpperInvariant() : sanitizedSearch;

            // MethodInfo for string.Contains
            MethodInfo containsMethod = typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;

            foreach (Expression<Func<T, string?>> selector in selectors)
            {
                // Replace the parameter in the selector with the new parameter
                Expression body = selector.RebindParameter(parameter);

                // Expression to check for null: x.Property != null
                BinaryExpression notNull = Expression.NotEqual(body, Expression.Constant(null, typeof(string)));

                Expression toTest = body;
                if (caseInsensitive)
                {
                    // call ToUpperInvariant() on property
                    toTest = Expression.Call(body, nameof(string.ToUpper), Type.EmptyTypes);
                }

                ConstantExpression right = Expression.Constant(term, typeof(string));
                MethodCallExpression containsCall = Expression.Call(toTest, containsMethod, right);

                // Combine the not-null and contains expressions: x.Property != null && x.Property.Contains(searchTerm)
                BinaryExpression andExpr = Expression.AndAlso(notNull, containsCall);

                combined = combined == null
                    ? andExpr
                    : Expression.OrElse(combined, andExpr);
            }

            // Final lambda expression: x => (x.Property1 != null && x.Property1.Contains(searchTerm)) || (x.Property2 != null && x.Property2.Contains(searchTerm)) || ...
            Expression<Func<T, bool>> lambda = Expression.Lambda<Func<T, bool>>(combined!, parameter);

            return source.Where(lambda);
        }
    }

}
