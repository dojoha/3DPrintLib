namespace PrintLib.Application.Processing;

/// <summary>
/// Memory shared by all background work. Whoever wants to load a file reserves its size first and waits
/// if there is no room. Waiting is served in order, so that large files are not starved by small ones.
/// </summary>
public sealed class MemoryBudget(long capacity)
{
    private readonly Lock _lock = new();
    private readonly LinkedList<(long Bytes, TaskCompletionSource Granted)> _waiting = new();
    private long _free = Math.Max(1, capacity);

    public long Capacity { get; } = Math.Max(1, capacity);

    /// <summary>More than the capacity is reduced to it: such a file is handled alone.</summary>
    public async Task<IDisposable> ReserveAsync(long bytes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var amount = Math.Clamp(bytes, 0, Capacity);
        var granted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        LinkedListNode<(long, TaskCompletionSource)> node;
        lock (_lock)
        {
            node = _waiting.AddLast((amount, granted));
            Grant();
        }

        await using (cancellationToken.Register(() =>
        {
            lock (_lock)
            {
                if (node.List is not null)
                {
                    _waiting.Remove(node);
                    granted.TrySetCanceled(cancellationToken);
                    Grant();
                }
            }
        }))
        {
            await granted.Task;
        }

        return new Reservation(this, amount);
    }

    private void Grant()
    {
        while (_waiting.First is { } first && first.Value.Bytes <= _free)
        {
            _free -= first.Value.Bytes;
            _waiting.RemoveFirst();
            first.Value.Granted.SetResult();
        }
    }

    private sealed class Reservation(MemoryBudget budget, long bytes) : IDisposable
    {
        private long _bytes = bytes;

        public void Dispose()
        {
            lock (budget._lock)
            {
                budget._free += Interlocked.Exchange(ref _bytes, 0);
                budget.Grant();
            }
        }
    }
}
