using System.Linq.Expressions;
using YifyCommon.Models.Constants;
using YifyCommon.Models.DataModels.Contracts;

namespace YifyCommon.Extensions
{
    public static class IQueryableExtensions
    {
        public static IQueryable<T> ApplyDataOrder<T>(this IQueryable<T> query, DataOrder order, params Expression<Func<T, object>>[] keySelectors)
            where T : class, IModel
        {
            if (keySelectors == null || keySelectors.Length == 0)
                keySelectors = [ r => r.Id ];

            var orderedQuery = order == DataOrder.Descending
                ? query.OrderByDescending(keySelectors[0])
                : query.OrderBy(keySelectors[0]);

            for (int i = 1; i < keySelectors.Length; i++)
            {
                orderedQuery = order == DataOrder.Descending
                    ? orderedQuery.ThenByDescending(keySelectors[i])
                    : orderedQuery.ThenBy(keySelectors[i]);
            }

            return orderedQuery;
        }

        public static IQueryable<T> Paginate<T>(this IQueryable<T> query, int page, int limit) 
            where T : class, IModel
        {
            if (page < 1) page = 1;
            if (limit < 1) limit = 10; // default limit if invalid

            int skip = (page - 1) * limit;
            return query.Skip(skip).Take(limit);
        }
    }
}
