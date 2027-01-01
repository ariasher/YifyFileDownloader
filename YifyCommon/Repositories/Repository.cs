using YifyCommon.Models.DataModels.Contracts;
using YifyCommon.Persistence;
using YifyCommon.Repositories.Contracts;

namespace YifyCommon.Repositories;

// All repositories sharing a scoped context participate in the same unit of work.
// SaveChanges owns the implicit write transaction, unless the caller supplies one.
public class Repository<T>(YTSDbContext dbContext) : IRepository<T> where T : class, IModel
{
    public void Add(T model) => dbContext.Add(model);

    public void Update(T model) => dbContext.Update(model);

    public void Delete(T model) => dbContext.Remove(model);

    public bool Commit()
    {
        if (!dbContext.ChangeTracker.HasChanges())
            return false;

        try
        {
            var changed = dbContext.SaveChanges() > 0;
            dbContext.ChangeTracker.Clear();
            return changed;
        }
        catch
        {
            dbContext.ChangeTracker.Clear();
            throw;
        }
    }

    // Discard pending changes in this unit of work, not a caller-owned transaction.
    public void Rollback() => dbContext.ChangeTracker.Clear();
}
