using Serilog;
using YifyCommon.Exceptions;
using YifyCommon.Logging;
using YifyCommon.Models.Utilities;

namespace YifyCommon.Collection;

public enum CollectionOutcome { Completed, Cancelled, Failed, Busy }

public sealed record PageCommitResult(int Movies, int Torrents);
public sealed record CollectionProgress(int Page, long PagesCommitted, long MoviesCommitted, long TorrentsCommitted);
public sealed record CollectionResult(CollectionOutcome Outcome, DateTime StartedAt, DateTime FinishedAt,
    long PagesCommitted, long MoviesCommitted, long TorrentsCommitted, long NextPage, string? Error);

public interface ICollectionPageSink
{
    // The persistence boundary owns its transaction. Return only when the page is committed.
    Task<PageCommitResult> CommitAsync(ExternalMoviePage page, CollectionSettings settings,
        DateTime runStartedAt, CancellationToken token);
}

public sealed class CollectionOrchestrator(IExternalMetadataClientFactory clients, ICollectionPageSink sink,
    ICollectionExecutionLock executionLock)
{
    public async Task<CollectionResult> RunAsync(SettingsSnapshot snapshot, FileLogStream stream,
        IProgress<CollectionProgress>? progress = null, CancellationToken token = default)
    {
        snapshot.Settings.EnsureValid(forExecution: true);
        if (stream is not (FileLogStream.ApiCollection or FileLogStream.DesktopCollection))
            throw new ArgumentOutOfRangeException(nameof(stream));
        var settings = snapshot.Settings.Collection;
        var startedAt = DateTime.UtcNow;
        long pages = 0, movies = 0, torrents = 0, nextPage = settings.StartPage;
        using var logger = FileLoggerFactory.Create(snapshot.Settings.Logging, stream);
        var log = logger.ForContext("RunId", Guid.NewGuid()).ForContext("SettingsRevision", snapshot.Revision);
        try
        {
            token.ThrowIfCancellationRequested();
            using var lease = executionLock.TryAcquire(token);
            if (lease is null)
            {
                log.Information("Metadata collection not started: another execution owns the database lock.");
                return Result(CollectionOutcome.Busy, "Another collection execution is already running.");
            }
            token.ThrowIfCancellationRequested();
            using var client = clients.Create(settings);
            log.Information("Metadata collection started at page {Page}", nextPage);
            if (settings.BypassTlsValidation) log.Warning("Outbound certificate validation is explicitly disabled for this run.");

            while (true)
            {
                token.ThrowIfCancellationRequested();
                if (nextPage > int.MaxValue) throw new ApiException("Metadata pagination exceeds the supported page range.");
                var requestedPage = (int)nextPage;
                var page = await client.FetchAsync(requestedPage, token);
                token.ThrowIfCancellationRequested();
                var committed = await sink.CommitAsync(page, settings, startedAt, token);
                pages++;
                movies += committed.Movies;
                torrents += committed.Torrents;
                nextPage++;
                log.Information("Page {Page} committed: {Movies} of {Received} movies and {Torrents} torrents",
                    requestedPage, committed.Movies, page.Movies.Count, committed.Torrents);
                Report(progress, new(requestedPage, pages, movies, torrents), log);
                if (!page.HasMore) return Result(CollectionOutcome.Completed);
                await Task.Delay(settings.DelayMilliseconds, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            log.Information("Metadata collection cancelled after {Pages} committed pages", pages);
            return Result(CollectionOutcome.Cancelled);
        }
        catch (Exception ex)
        {
            // No raw body, URL, or external error message is logged.
            var error = ex is ApiException ? ex.Message : "Collection failed while processing a page.";
            log.Error("Metadata collection failed after {Pages} committed pages: {ErrorType}", pages, ex.GetType().Name);
            return Result(CollectionOutcome.Failed, error);
        }

        CollectionResult Result(CollectionOutcome outcome, string? error = null) =>
            new(outcome, startedAt, DateTime.UtcNow, pages, movies, torrents, nextPage, error);
    }

    private static void Report(IProgress<CollectionProgress>? progress, CollectionProgress value, ILogger logger)
    {
        if (progress is null) return;
        try { progress.Report(value); }
        catch (Exception ex) { logger.Warning("Progress observer failed ({ErrorType})", ex.GetType().Name); }
    }
}
