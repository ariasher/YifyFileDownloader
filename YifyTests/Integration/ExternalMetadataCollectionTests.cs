using System.Net;
using System.Text;
using System.Text.Json;
using YifyCommon.Collection;
using YifyCommon.Exceptions;
using YifyCommon.Logging;
using YifyCommon.Models.Constants;
using YifyCommon.Models.Utilities;

namespace YifyTests.Integration;

public sealed class ExternalMetadataCollectionTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "YifyCollectionTests", Guid.NewGuid().ToString("N"));

    private static CollectionSettings Settings => new()
    {
        Endpoint = "https://example.invalid/metadata", PageSize = 2, DelayMilliseconds = 0, Genre = MovieGenre.Sci_Fi
    };

    private sealed class Handler(Func<int, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Requests.Add(request.RequestUri!);
            return Task.FromResult(respond(Requests.Count));
        }
    }

    private static HttpResponseMessage Response(int page, long total, params int[] ids) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                status = "ok", data = new { movie_count = total, limit = 2, page_number = page,
                    movies = ids.Select(id => new { id, title = "synthetic" }).ToArray() }
            }), Encoding.UTF8, "application/json")
        };

    [Fact]
    public async Task ClientBuildsMetadataQueryAndParsesEnvelopeWithoutAdditionalRequests()
    {
        using var handler = new Handler(_ => Response(1, 3, 100, 100));
        using var client = new ExternalMetadataClient(Settings, handler);
        var result = await client.FetchAsync(1);
        Assert.Equal(new int?[] { 100, 100 }, result.Movies.Select(movie => movie.Id));
        Assert.True(result.HasMore);
        Assert.Equal(3L, result.TotalCount);
        var uri = Assert.Single(handler.Requests);
        Assert.Equal("/metadata", uri.AbsolutePath);
        Assert.Contains("limit=2&page=1&minimum_rating=5&genre=sci-fi", uri.Query);
        Assert.Contains("movie_count", result.RawJson);
    }

    [Fact]
    public void TlsHandlerUsesPlatformDefaultsAndExplicitBypassOnly()
    {
        using var normal = ExternalMetadataClient.CreateHandler(false);
        using var bypass = ExternalMetadataClient.CreateHandler(true);
        Assert.Null(normal.ServerCertificateCustomValidationCallback);
        Assert.NotNull(bypass.ServerCertificateCustomValidationCallback);
        Assert.False(normal.AllowAutoRedirect);
        Assert.Equal(System.Security.Authentication.SslProtocols.None, normal.SslProtocols);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.Redirect)]
    public async Task HttpErrorFailsWithoutRetry(HttpStatusCode code)
    {
        using var handler = new Handler(_ => new HttpResponseMessage(code));
        using var client = new ExternalMetadataClient(Settings, handler);
        await Assert.ThrowsAsync<ApiException>(() => client.FetchAsync(1));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task MalformedOrInconsistentPageFailsInsteadOfSilentlyCompleting()
    {
        using var malformed = new Handler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("not-json") });
        using var first = new ExternalMetadataClient(Settings, malformed);
        await Assert.ThrowsAsync<ApiException>(() => first.FetchAsync(1));
        using var inconsistent = new Handler(_ => Response(1, 3, 100));
        using var second = new ExternalMetadataClient(Settings, inconsistent);
        await Assert.ThrowsAsync<ApiException>(() => second.FetchAsync(1));
        using var wrongPage = new Handler(_ => Response(2, 3, 100, 101));
        using var third = new ExternalMetadataClient(Settings, wrongPage);
        await Assert.ThrowsAsync<ApiException>(() => third.FetchAsync(1));
    }

    private sealed class Factory(Handler handler) : IExternalMetadataClientFactory
    {
        public IExternalMetadataClient Create(CollectionSettings settings) => new ExternalMetadataClient(settings, handler);
    }

    private sealed class FixtureLock(bool busy = false) : ICollectionExecutionLock
    {
        public int Releases { get; private set; }
        public IDisposable? TryAcquire(CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            return busy ? null : new Lease(() => Releases++);
        }
        private sealed class Lease(Action release) : IDisposable
        {
            public void Dispose() => release();
        }
    }

    private sealed class Journal : ICollectionExecutionJournal
    {
        public Task<ExecutionCheckpoint> BeginAsync(SettingsSnapshot? snapshot, CollectionSource source, Guid? resumeId, CancellationToken token)
            => Task.FromResult(new ExecutionCheckpoint(Guid.NewGuid(), source, DateTime.UtcNow, snapshot!, snapshot!.Settings.Collection.StartPage, 0, 0, 0, true));
        public Task SetPausedAsync(Guid id, bool paused, CancellationToken token) => Task.CompletedTask;
        public Task FinishAsync(Guid id, CollectionOutcome outcome, string? error) => Task.CompletedTask;
    }

    private sealed class Sink(Action? afterCommit = null) : ICollectionPageSink
    {
        public List<int> CommittedPages { get; } = [];
        public List<int?> MovieIds { get; } = [];

        public Task<PageCommitResult> CommitAsync(ExternalMoviePage page, CollectionSettings settings,
            DateTime runStartedAt, CancellationToken token, Guid? executionId = null)
        {
            token.ThrowIfCancellationRequested();
            CommittedPages.Add(page.Page);
            MovieIds.AddRange(page.Movies.Select(movie => movie.Id));
            afterCommit?.Invoke();
            return Task.FromResult(new PageCommitResult(page.Movies.Count, 0));
        }
    }

    private SettingsSnapshot Snapshot() => new(1, null, new ApplicationSettings
    {
        Collection = Settings, Logging = new FileLoggingSettings { Directory = directory }
    });

    [Fact]
    public async Task OrchestratorCommitsAllPagesIncludingDuplicateIdsAndStopsAtReportedEnd()
    {
        using var handler = new Handler(call => call == 1 ? Response(1, 3, 100, 100) : Response(2, 3, 100));
        var sink = new Sink();
        var result = await new CollectionOrchestrator(new Factory(handler), sink, new FixtureLock(), new Journal())
            .RunAsync(Snapshot(), FileLogStream.ApiCollection);
        Assert.Equal(CollectionOutcome.Completed, result.Outcome);
        Assert.Equal(new[] { 1, 2 }, sink.CommittedPages);
        Assert.Equal(new int?[] { 100, 100, 100 }, sink.MovieIds);
        Assert.Equal(3L, result.MoviesCommitted);
        Assert.Equal(2L, result.PagesCommitted);
        Assert.Equal(3L, result.NextPage);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task ExternalFailureRetainsCommittedPagesAndDoesNotRequestAgain()
    {
        using var handler = new Handler(call => call == 1 ? Response(1, 3, 100, 101) : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var sink = new Sink();
        var executionLock = new FixtureLock();
        var result = await new CollectionOrchestrator(new Factory(handler), sink, executionLock, new Journal())
            .RunAsync(Snapshot(), FileLogStream.ApiCollection);
        Assert.Equal(CollectionOutcome.Failed, result.Outcome);
        Assert.Equal(1, executionLock.Releases);
        Assert.Equal(2L, result.NextPage);
        Assert.Equal(2L, result.MoviesCommitted);
        Assert.Equal(new[] { 1 }, sink.CommittedPages);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task CancellationAfterCommitRetainsPreviousPageWithoutAnotherRequest()
    {
        using var cancellation = new CancellationTokenSource();
        using var handler = new Handler(_ => Response(1, 3, 100, 101));
        var sink = new Sink(cancellation.Cancel);
        var executionLock = new FixtureLock();
        var result = await new CollectionOrchestrator(new Factory(handler), sink, executionLock, new Journal())
            .RunAsync(Snapshot(), FileLogStream.DesktopCollection, token: cancellation.Token);
        Assert.Equal(CollectionOutcome.Cancelled, result.Outcome);
        Assert.Equal(1, executionLock.Releases);
        Assert.Single(sink.CommittedPages);
        Assert.Single(handler.Requests);
        Assert.Equal(2L, result.NextPage);
    }

    [Fact]
    public async Task EmptyResponseIsSuccessfulNoChangeRun()
    {
        using var handler = new Handler(_ => Response(1, 0));
        var sink = new Sink();
        var result = await new CollectionOrchestrator(new Factory(handler), sink, new FixtureLock(), new Journal())
            .RunAsync(Snapshot(), FileLogStream.ApiCollection);
        Assert.Equal(CollectionOutcome.Completed, result.Outcome);
        Assert.Equal(0L, result.MoviesCommitted);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task BusyExecutionDoesNotCallClientOrSink()
    {
        using var handler = new Handler(_ => throw new InvalidOperationException("Must not fetch when locked."));
        var sink = new Sink();
        var result = await new CollectionOrchestrator(new Factory(handler), sink, new FixtureLock(busy: true), new Journal())
            .RunAsync(Snapshot(), FileLogStream.ApiCollection);
        Assert.Equal(CollectionOutcome.Busy, result.Outcome);
        Assert.Equal(0L, result.PagesCommitted);
        Assert.Empty(sink.CommittedPages);
        Assert.Empty(handler.Requests);
    }

    public void Dispose()
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    }
}
