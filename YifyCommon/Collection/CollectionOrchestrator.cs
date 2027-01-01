using Serilog;
using Serilog.Core;
using YifyCommon.Exceptions;
using YifyCommon.Logging;
using YifyCommon.Models.Utilities;

namespace YifyCommon.Collection;

public enum CollectionOutcome { Completed, Cancelled, Failed, Busy }

public sealed record PageCommitResult(int Movies, int Torrents);
public sealed record CollectionProgress(int Page, long PagesCommitted, long MoviesCommitted, long TorrentsCommitted);
public sealed record CollectionResult(CollectionOutcome Outcome, DateTime StartedAt, DateTime FinishedAt,
    long PagesCommitted, long MoviesCommitted, long TorrentsCommitted, long NextPage, string? Error, Guid? ExecutionId = null);

public interface ICollectionPageSink
{
    // The persistence boundary owns its transaction. Return only when page and checkpoint commit.
    Task<PageCommitResult> CommitAsync(ExternalMoviePage page, CollectionSettings settings,
        DateTime runStartedAt, CancellationToken token, Guid? executionId = null);
}

public sealed class CollectionOrchestrator(IExternalMetadataClientFactory clients, ICollectionPageSink sink,
    ICollectionExecutionLock executionLock, ICollectionExecutionJournal journal)
{
    public Task<CollectionResult> RunAsync(SettingsSnapshot snapshot, FileLogStream stream,
        IProgress<CollectionProgress>? progress = null, CancellationToken token = default,
        CollectionRunControl? control = null, CollectionSource? source = null) =>
        RunCoreAsync(snapshot, stream, source ?? (stream == FileLogStream.DesktopCollection ? CollectionSource.Desktop : CollectionSource.Recurring),
            null, progress, token, control);

    public Task<CollectionResult> ResumeInterruptedAsync(Guid id, FileLogStream stream,
        IProgress<CollectionProgress>? progress = null, CancellationToken token = default,
        CollectionRunControl? control = null) =>
        RunCoreAsync(null, stream, CollectionSource.OneTime, id, progress, token, control);

    private async Task<CollectionResult> RunCoreAsync(SettingsSnapshot? snapshot, FileLogStream stream,
        CollectionSource source, Guid? resumeId, IProgress<CollectionProgress>? progress,
        CancellationToken callerToken, CollectionRunControl? control)
    {
        if (stream is not (FileLogStream.ApiCollection or FileLogStream.DesktopCollection))
            throw new ArgumentOutOfRangeException(nameof(stream));
        snapshot?.Settings.EnsureValid(forExecution: true);
        using var linked = control is null ? null : CancellationTokenSource.CreateLinkedTokenSource(callerToken, control.StopToken);
        var token = linked?.Token ?? callerToken;
        var startedAt = DateTime.UtcNow;
        long pages = 0, movies = 0, torrents = 0, nextPage = snapshot?.Settings.Collection.StartPage ?? 1;
        var outcome = CollectionOutcome.Failed;
        string? error = null;
        IDisposable? lease = null;
        ExecutionCheckpoint? checkpoint = null;
        Logger? logger = null;
        ILogger? log = null;
        try
        {
            token.ThrowIfCancellationRequested();
            lease = executionLock.TryAcquire(token);
            if (lease is null)
            {
                outcome = CollectionOutcome.Busy;
                error = "Another collection execution is already running.";
            }
            else
            {
                checkpoint = await journal.BeginAsync(snapshot, source, resumeId, token);
                control?.Attach(checkpoint.Id);
                var run = checkpoint.Snapshot;
                var settings = run.Settings.Collection;
                startedAt = checkpoint.StartedAt;
                pages = checkpoint.PagesCommitted;
                movies = checkpoint.MoviesCommitted;
                torrents = checkpoint.TorrentsCommitted;
                nextPage = checkpoint.NextPage;
                logger = FileLoggerFactory.Create(run.Settings.Logging, stream);
                log = logger.ForContext("RunId", checkpoint.Id).ForContext("SettingsRevision", run.Revision);
                token.ThrowIfCancellationRequested();
                using var client = clients.Create(settings);
                log.Information("Metadata collection started or resumed at page {Page}", nextPage);
                if (settings.BypassTlsValidation) log.Warning("Outbound certificate validation is explicitly disabled for this run.");

                while (true)
                {
                    token.ThrowIfCancellationRequested();
                    if (control is not null) await control.WaitAtBoundaryAsync(checkpoint.Id, journal, token);
                    if (nextPage > int.MaxValue) throw new ApiException("Metadata pagination exceeds the supported page range.");
                    var requestedPage = (int)nextPage;
                    var page = await client.FetchAsync(requestedPage, token);
                    token.ThrowIfCancellationRequested();
                    var committed = await sink.CommitAsync(page, settings, startedAt, token, checkpoint.Id);
                    pages++;
                    movies += committed.Movies;
                    torrents += committed.Torrents;
                    nextPage++;
                    log.Information("Page {Page} committed: {Movies} of {Received} movies and {Torrents} torrents",
                        requestedPage, committed.Movies, page.Movies.Count, committed.Torrents);
                    Report(progress, new(requestedPage, pages, movies, torrents), log);
                    if (!page.HasMore)
                    {
                        outcome = CollectionOutcome.Completed;
                        break;
                    }
                    if (control is not null) await control.WaitAtBoundaryAsync(checkpoint.Id, journal, token);
                    await Task.Delay(settings.DelayMilliseconds, token);
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            outcome = CollectionOutcome.Cancelled;
            log?.Information("Metadata collection cancelled after {Pages} committed pages", pages);
        }
        catch (Exception ex)
        {
            outcome = CollectionOutcome.Failed;
            error = ex is ApiException ? ex.Message : "Collection failed before or while processing a page.";
            log?.Error("Metadata collection failed after {Pages} committed pages: {ErrorType}", pages, ex.GetType().Name);
        }
        finally
        {
            // Keep OS ownership through terminal journal persistence, even if stopping was requested.
            if (checkpoint is not null)
            {
                try { await journal.FinishAsync(checkpoint.Id, outcome, error); }
                catch (Exception ex)
                {
                    outcome = CollectionOutcome.Failed;
                    error = "Collection ended but final execution status could not be saved; recovery will reconcile the durable checkpoint.";
                    log?.Error("Execution finalization failed ({ErrorType})", ex.GetType().Name);
                }
            }
            try { logger?.Dispose(); }
            finally
            {
                try { lease?.Dispose(); }
                finally { control?.Complete(); }
            }
        }
        return new(outcome, startedAt, DateTime.UtcNow, pages, movies, torrents, nextPage, error, checkpoint?.Id);
    }

    private static void Report(IProgress<CollectionProgress>? progress, CollectionProgress value, ILogger logger)
    {
        if (progress is null) return;
        try { progress.Report(value); }
        catch (Exception ex) { logger.Warning("Progress observer failed ({ErrorType})", ex.GetType().Name); }
    }
}
