using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using YifyCommon.Exceptions;
using YifyCommon.Extensions;
using YifyCommon.Models.Constants;
using YifyCommon.Models.DataModels.Contracts;
using YifyCommon.Repositories.Contracts;
using YifyCommon.Services.Contracts;

namespace YifyCommon.Services
{
    public class QueryableService<T> : IDataQueryService<T> where T : class, IModel
    {
        protected readonly IRepositoryQueryable<T> _queryRepository;

        public QueryableService(IRepositoryQueryable<T> queryRepository)
        {
            _queryRepository = queryRepository;
        }

        private IQueryable<T> GetByIdQuery(long id)
        {
            if (id <= 0)
                throw InvalidId(id);

            return _queryRepository.GetAll(false, r => r.Id == id);
        }

        private static InvalidDataModelException InvalidId(long id) =>
            new($"The Data Model: {typeof(T)} with id: {id} is invalid.");

        private IQueryable<T> GetQuery(bool all, Expression<Func<T, bool>>? condition = null) =>
            _queryRepository.GetAll(all, condition);

        private static IQueryable<T> OrderQuery(
            IQueryable<T> query, DataOrder order, Expression<Func<T, object>>[] keySelectors,
            int? limit = null, int page = 1)
        {
            if (limit.HasValue && limit.Value < 1)
                throw new InvalidDataException($"The limit parameter with value {limit} is invalid.");

            if (page < 1)
                throw new InvalidDataException($"The page parameter with value {page} is invalid.");

            var ordered = query.ApplyDataOrder(order, keySelectors);
            return limit.HasValue ? ordered.Paginate(page, limit.Value) : ordered;
        }

        public T Get(long id) =>
            GetByIdQuery(id).FirstOrDefault() ?? throw InvalidId(id);

        public T Get<TProperty>(long id, Expression<Func<T, TProperty>> include) =>
            GetByIdQuery(id).Include(include).FirstOrDefault() ?? throw InvalidId(id);

        public async Task<T> GetAsync(long id) =>
            (await GetByIdQuery(id).FirstOrDefaultAsync()) ?? throw InvalidId(id);

        public async Task<T> GetAsync<TProperty>(long id, Expression<Func<T, TProperty>> include) =>
            (await GetByIdQuery(id).Include(include).FirstOrDefaultAsync()) ?? throw InvalidId(id);

        public IEnumerable<T> GetAll(DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(true), order, keySelectors).ToList();

        public IEnumerable<T> GetAll(Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(true, condition), order, keySelectors).ToList();

        public IEnumerable<T> GetAll<TProperty>(Expression<Func<T,TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(true).Include(include), order, keySelectors).ToList();

        public IEnumerable<T> GetAll<TProperty>(Expression<Func<T, bool>> condition, Expression<Func<T,TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(true, condition).Include(include), order, keySelectors).ToList();

        public IEnumerable<T> GetAll(int limit, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(true), order, keySelectors, limit).ToList();

        public IEnumerable<T> GetAll(int limit, Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(true, condition), order, keySelectors, limit).ToList();

        public IEnumerable<T> GetAll<TProperty>(int limit, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(true).Include(include), order, keySelectors, limit).ToList();

        public IEnumerable<T> GetAll<TProperty>(int limit, Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(true, condition).Include(include), order, keySelectors, limit).ToList();

        public IEnumerable<T> GetAll(int limit, int page, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(true), order, keySelectors, limit, page).ToList();

        public IEnumerable<T> GetAll(int limit, int page, Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(true, condition), order, keySelectors, limit, page).ToList();

        public IEnumerable<T> GetAll<TProperty>(int limit, int page, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(true).Include(include), order, keySelectors, limit, page).ToList();

        public IEnumerable<T> GetAll<TProperty>(int limit, int page, Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(true, condition).Include(include), order, keySelectors, limit, page).ToList();

        public IEnumerable<T> GetAllActive(DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(false), order, keySelectors).ToList();

        public IEnumerable<T> GetAllActive(Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(false, condition), order, keySelectors).ToList();

        public IEnumerable<T> GetAllActive<TProperty>(Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(false).Include(include), order, keySelectors).ToList();

        public IEnumerable<T> GetAllActive<TProperty>(Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(false, condition).Include(include), order, keySelectors).ToList();

        public IEnumerable<T> GetAllActive(int limit, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(false), order, keySelectors, limit).ToList();

        public IEnumerable<T> GetAllActive(int limit, Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(false, condition), order, keySelectors, limit).ToList();

        public IEnumerable<T> GetAllActive<TProperty>(int limit, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(false).Include(include), order, keySelectors, limit).ToList();

        public IEnumerable<T> GetAllActive<TProperty>(int limit, Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(false, condition).Include(include), order, keySelectors, limit).ToList();

        public IEnumerable<T> GetAllActive(int limit, int page, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(false), order, keySelectors, limit, page).ToList();

        public IEnumerable<T> GetAllActive(int limit, int page, Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(false, condition), order, keySelectors, limit, page).ToList();

        public IEnumerable<T> GetAllActive<TProperty>(int limit, int page, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(false).Include(include), order, keySelectors, limit, page).ToList();

        public IEnumerable<T> GetAllActive<TProperty>(int limit, int page, Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            OrderQuery(GetQuery(false, condition).Include(include), order, keySelectors, limit, page).ToList();

        public async Task<IEnumerable<T>> GetAllActiveAsync(DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(false), order, keySelectors).ToListAsync();

        public async Task<IEnumerable<T>> GetAllActiveAsync(Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(false, condition), order, keySelectors).ToListAsync();

        public async Task<IEnumerable<T>> GetAllActiveAsync<TProperty>(Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(false).Include(include), order, keySelectors).ToListAsync();

        public async Task<IEnumerable<T>> GetAllActiveAsync<TProperty>(Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(false, condition).Include(include), order, keySelectors).ToListAsync();

        public async Task<IEnumerable<T>> GetAllActiveAsync(int limit, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(false), order, keySelectors, limit).ToListAsync();

        public async Task<IEnumerable<T>> GetAllActiveAsync(int limit, Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(false, condition), order, keySelectors, limit).ToListAsync();

        public async Task<IEnumerable<T>> GetAllActiveAsync<TProperty>(int limit, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(false).Include(include), order, keySelectors, limit).ToListAsync();

        public async Task<IEnumerable<T>> GetAllActiveAsync<TProperty>(int limit, Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(false, condition).Include(include), order, keySelectors, limit).ToListAsync();

        public async Task<IEnumerable<T>> GetAllActiveAsync(int limit, int page, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(false), order, keySelectors, limit, page).ToListAsync();

        public async Task<IEnumerable<T>> GetAllActiveAsync(int limit, int page, Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(false, condition), order, keySelectors, limit, page).ToListAsync();

        public async Task<IEnumerable<T>> GetAllActiveAsync<TProperty>(int limit, int page, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(false).Include(include), order, keySelectors, limit, page).ToListAsync();

        public async Task<IEnumerable<T>> GetAllActiveAsync<TProperty>(int limit, int page, Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(false, condition).Include(include), order, keySelectors, limit, page).ToListAsync();

        public async Task<IEnumerable<T>> GetAllAsync(DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(true), order, keySelectors).ToListAsync();

        public async Task<IEnumerable<T>> GetAllAsync(Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(true, condition), order, keySelectors).ToListAsync();

        public async Task<IEnumerable<T>> GetAllAsync<TProperty>(Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(true).Include(include), order, keySelectors).ToListAsync();

        public async Task<IEnumerable<T>> GetAllAsync<TProperty>(Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(true, condition).Include(include), order, keySelectors).ToListAsync();

        public async Task<IEnumerable<T>> GetAllAsync(int limit, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(true), order, keySelectors, limit).ToListAsync();

        public async Task<IEnumerable<T>> GetAllAsync(int limit, Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(true, condition), order, keySelectors, limit).ToListAsync();

        public async Task<IEnumerable<T>> GetAllAsync<TProperty>(int limit, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(true).Include(include), order, keySelectors, limit).ToListAsync();

        public async Task<IEnumerable<T>> GetAllAsync<TProperty>(int limit, Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(true, condition).Include(include), order, keySelectors, limit).ToListAsync();

        public async Task<IEnumerable<T>> GetAllAsync(int limit, int page, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(true), order, keySelectors, limit, page).ToListAsync();

        public async Task<IEnumerable<T>> GetAllAsync(int limit, int page, Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(true, condition), order, keySelectors, limit, page).ToListAsync();

        public async Task<IEnumerable<T>> GetAllAsync<TProperty>(int limit, int page, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(true).Include(include), order, keySelectors, limit, page).ToListAsync();

        public async Task<IEnumerable<T>> GetAllAsync<TProperty>(int limit, int page, Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors) =>
            await OrderQuery(GetQuery(true, condition).Include(include), order, keySelectors, limit, page).ToListAsync();

    }
}
