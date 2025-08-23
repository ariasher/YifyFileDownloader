using System.Linq.Expressions;
using YifyCommon.Models.Constants;

namespace YifyCommon.Services.Contracts
{
    public interface IDataQueryService<T> where T : class, Models.DataModels.Contracts.IModel
    {
        // Get by ID
        T Get(long id);
        T Get<TProperty>(long id, Expression<Func<T, TProperty>> include);


        // Async Get by ID
        Task<T> GetAsync(long id);
        Task<T> GetAsync<TProperty>(long id, Expression<Func<T, TProperty>> include);


        // Get All
        IEnumerable<T> GetAll(DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAll<TProperty>(Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAll(Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAll<TProperty>(Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);

        IEnumerable<T> GetAll(int limit, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAll<TProperty>(int limit, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAll(int limit, Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAll<TProperty>(int limit, Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);

        IEnumerable<T> GetAll(int limit, int page, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAll<TProperty>(int limit, int page, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAll(int limit, int page, Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAll<TProperty>(int limit, int page, Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);


        // Get All Active
        IEnumerable<T> GetAllActive(DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAllActive<TProperty>(Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAllActive(Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAllActive<TProperty>(Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);

        IEnumerable<T> GetAllActive(int limit, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAllActive<TProperty>(int limit, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAllActive(int limit, Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAllActive<TProperty>(int limit, Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);

        IEnumerable<T> GetAllActive(int limit, int page, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAllActive<TProperty>(int limit, int page, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAllActive(int limit, int page, Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        IEnumerable<T> GetAllActive<TProperty>(int limit, int page, Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);


        // Async Get All
        Task<IEnumerable<T>> GetAllAsync(DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllAsync<TProperty>(Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllAsync(Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllAsync<TProperty>(Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);

        Task<IEnumerable<T>> GetAllAsync(int limit, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllAsync<TProperty>(int limit, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllAsync(int limit, Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllAsync<TProperty>(int limit, Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);

        Task<IEnumerable<T>> GetAllAsync(int limit, int page, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllAsync<TProperty>(int limit, int page, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllAsync(int limit, int page, Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllAsync<TProperty>(int limit, int page, Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);


        // Async Get All Active
        Task<IEnumerable<T>> GetAllActiveAsync(DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllActiveAsync<TProperty>(Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllActiveAsync(Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllActiveAsync<TProperty>(Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);

        Task<IEnumerable<T>> GetAllActiveAsync(int limit, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllActiveAsync<TProperty>(int limit, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllActiveAsync(int limit, Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllActiveAsync<TProperty>(int limit, Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);

        Task<IEnumerable<T>> GetAllActiveAsync(int limit, int page, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllActiveAsync<TProperty>(int limit, int page, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllActiveAsync(int limit, int page, Expression<Func<T, bool>> condition, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
        Task<IEnumerable<T>> GetAllActiveAsync<TProperty>(int limit, int page, Expression<Func<T, bool>> condition, Expression<Func<T, TProperty>> include, DataOrder order = DataOrder.None, params Expression<Func<T, object>>[] keySelectors);
    }
}
