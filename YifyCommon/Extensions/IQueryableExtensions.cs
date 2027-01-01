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

            // Every sort uses the primary key as its final tie-breaker.
            return order == DataOrder.Descending
                ? orderedQuery.ThenByDescending(r => r.Id)
                : orderedQuery.ThenBy(r => r.Id);
        }

        public static IQueryable<T> Paginate<T>(this IQueryable<T> query, int page, int limit) 
            where T : class, IModel
        {
            if (page < 1) page = 1;
            if (limit < 1) limit = 10; // default limit if invalid

            long skip = ((long)page - 1) * limit;
            // IQueryable.Skip accepts an Int32; never wrap a huge offset to a different page.
            return skip > int.MaxValue ? query.Where(_ => false) : query.Skip((int)skip).Take(limit);
        }
    }
}
