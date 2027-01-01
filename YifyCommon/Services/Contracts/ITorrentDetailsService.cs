using YifyCommon.Models.Constants;
using YifyCommon.Models.DataModels;
using YifyCommon.Models.Utilities;

namespace YifyCommon.Services.Contracts;

public interface ITorrentDetailsService : IDataQueryService<TorrentDetails>
{
    Task<PagedResult<TorrentDetails>> SearchAsync(int page, int limit, MetadataScope scope,
        TorrentSearchCriteria criteria, CancellationToken cancellationToken = default);
    Task<List<TorrentDetails>> ExportAsync(MetadataScope scope, TorrentSearchCriteria criteria, long[]? ids,
        CancellationToken cancellationToken = default);
    Task<TorrentDetails?> FindDetailAsync(long id, MetadataScope scope, CancellationToken cancellationToken = default);
    Task<MetadataWriteResult<TorrentDetails>> CreateAsync(TorrentCreateInput input, CancellationToken cancellationToken = default);
    Task<MetadataWriteResult<TorrentDetails>> UpdateAsync(long id, TorrentMetadataInput input, CancellationToken cancellationToken = default);
    Task<MetadataWriteResult<TorrentDetails>> ChangeLifecycleAsync(long id, MetadataLifecycleAction action, CancellationToken cancellationToken = default);
}
