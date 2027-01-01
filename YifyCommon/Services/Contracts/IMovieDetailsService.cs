using System.Linq.Expressions;
using YifyCommon.Models.Constants;
using YifyCommon.Models.DataModels;
using YifyCommon.Models.Utilities;

namespace YifyCommon.Services.Contracts;

public interface IMovieDetailsService : IDataManipulationServiceAsync<MovieDetails>, IDataQueryService<MovieDetails>
{
    Task<PagedResult<MovieDetails>> SearchAsync(int page, int limit, MetadataScope scope,
        Expression<Func<MovieDetails, bool>>? condition, DataOrder order,
        Expression<Func<MovieDetails, object>>[] keySelectors, CancellationToken cancellationToken = default);

    Task<List<MovieDetails>> ExportAsync(MetadataScope scope, Expression<Func<MovieDetails, bool>>? condition,
        DataOrder order, Expression<Func<MovieDetails, object>>[] keySelectors, long[]? ids,
        CancellationToken cancellationToken = default);

    Task<MovieDetails?> FindDetailAsync(long id, MetadataScope scope, CancellationToken cancellationToken = default);
    Task<MovieDetails> CreateAsync(MovieMetadataInput input, CancellationToken cancellationToken = default);
    Task<MetadataWriteResult<MovieDetails>> UpdateAsync(long id, MovieMetadataInput input, CancellationToken cancellationToken = default);
    Task<MetadataWriteResult<MovieDetails>> ChangeLifecycleAsync(long id, MetadataLifecycleAction action, CancellationToken cancellationToken = default);
}
