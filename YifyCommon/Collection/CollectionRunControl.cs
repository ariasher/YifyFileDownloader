namespace YifyCommon.Collection;

// Controls are local to a running execution. Only the worker persists actual page-boundary states.
public sealed class CollectionRunControl : IDisposable
{
    private readonly object gate = new();
    private readonly CancellationTokenSource cancelled = new();
    private TaskCompletionSource<bool>? pause;
    private bool finished;
    private bool stopRequested;
    private Guid? executionId;

    public CancellationToken StopToken => cancelled.Token;
    public Guid? ExecutionId { get { lock (gate) return executionId; } }
    public bool IsPauseRequested { get { lock (gate) return pause is not null; } }

    public bool RequestPause()
    {
        lock (gate)
        {
            if (finished || stopRequested || pause is not null) return false;
            pause = new(TaskCreationOptions.RunContinuationsAsynchronously);
            return true;
        }
    }

    public bool Resume()
    {
        lock (gate)
        {
            if (finished || stopRequested || pause is null) return false;
            var signal = pause;
            pause = null;
            signal.TrySetResult(true);
            return true;
        }
    }

    public bool RequestStop()
    {
        lock (gate)
        {
            if (finished || stopRequested) return false;
            stopRequested = true;
        }
        cancelled.Cancel();
        return true;
    }

    internal void Attach(Guid id) { lock (gate) executionId = id; }

    internal async Task WaitAtBoundaryAsync(Guid id, ICollectionExecutionJournal journal, CancellationToken token)
    {
        while (true)
        {
            token.ThrowIfCancellationRequested();
            Task? wait;
            lock (gate) wait = pause?.Task;
            if (wait is null) return;
            await journal.SetPausedAsync(id, paused: true, token);
            await wait.WaitAsync(token);
            await journal.SetPausedAsync(id, paused: false, token);
        }
    }

    internal void Complete()
    {
        lock (gate)
        {
            finished = true;
            pause?.TrySetResult(true);
            pause = null;
        }
    }

    // The owner disposes only after the worker has completed.
    public void Dispose() => cancelled.Dispose();
}
