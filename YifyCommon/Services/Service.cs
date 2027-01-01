using YifyCommon.Models.DataModels.Contracts;
using YifyCommon.Repositories.Contracts;
using YifyCommon.Services.Contracts;

namespace YifyCommon.Services;

public class Service<T> : QueryableService<T>, IDataManipulationService<T>, IDataManipulationServiceAsync<T> where T : class, IModel
{
    protected readonly IRepository<T> _repository;
    protected readonly IRepositoryAsync<T> _repositoryAwaitable;

    public Service(IRepositoryContainer<T> container) : base(container.Query)
    {
        _repository = container.Repository;
        _repositoryAwaitable = container.RepositoryAwaitable;
    }

    private void Write(Action stage)
    {
        try
        {
            stage();
            _repository.Commit();
        }
        catch
        {
            _repository.Rollback();
            throw;
        }
    }

    private async Task WriteAsync(Func<Task> stage)
    {
        try
        {
            await stage();
            await _repositoryAwaitable.CommitAsync();
        }
        catch
        {
            await _repositoryAwaitable.RollbackAsync();
            throw;
        }
    }

    public void AddRecord(T model) => Write(() => _repository.Add(model));
    public Task AddRecordAsync(T model) => WriteAsync(() => _repositoryAwaitable.AddAsync(model));
    public void DeleteRecord(T model) => Write(() => _repository.Delete(model));
    public void DeleteRecord(long id) => DeleteRecord(Get(id));
    public Task DeleteRecordAsync(T model) => WriteAsync(() => _repositoryAwaitable.DeleteAsync(model));
    public async Task DeleteRecordAsync(long id) => await DeleteRecordAsync(await GetAsync(id));
    public void UpdateRecord(T model) => Write(() => _repository.Update(model));
    public Task UpdateRecordAsync(T model) => WriteAsync(() => _repositoryAwaitable.UpdateAsync(model));
}
