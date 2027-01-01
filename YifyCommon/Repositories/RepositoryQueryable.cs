using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using YifyCommon.Models.DataModels.Contracts;
using YifyCommon.Persistence;
using YifyCommon.Repositories.Contracts;

namespace YifyCommon.Repositories;

public class RepositoryQueryable<T>(YTSDbContext dbContext) : IRepositoryQueryable<T> where T : class, IModel
{
    public IQueryable<T> GetAll(bool all) => GetAll(all, null);

    public IQueryable<T> GetAll(bool all, Expression<Func<T, bool>>? predicate = null)
    {
        IQueryable<T> query = dbContext.Set<T>().AsNoTracking();

        if (!all)
            query = query.Where(model => model.IsActive == true && model.DeletedAt == null);

        return predicate is null ? query : query.Where(predicate);
    }
}
