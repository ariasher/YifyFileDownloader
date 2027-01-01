using YifyCommon.Models.DataModels.Contracts;
using YifyCommon.Persistence;
using YifyCommon.Repositories.Contracts;

namespace YifyCommon.Repositories;

public class RepositoryAsync<T>(YTSDbContext dbContext) : IRepositoryAsync<T> where T : class, IModel
{
    public async Task AddAsync(T model) => await dbContext.AddAsync(model);

    public Task UpdateAsync(T model)
    {
        dbContext.Update(model);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(T model)
    {
        dbContext.Remove(model);
        return Task.CompletedTask;
    }

    public async Task<bool> CommitAsync()
    {
        if (!dbContext.ChangeTracker.HasChanges())
            return false;

        try
        {
            var changed = await dbContext.SaveChangesAsync() > 0;
            dbContext.ChangeTracker.Clear();
            return changed;
        }
        catch
        {
            dbContext.ChangeTracker.Clear();
            throw;
        }
    }

    public Task RollbackAsync()
    {
        dbContext.ChangeTracker.Clear();
        return Task.CompletedTask;
    }
}
