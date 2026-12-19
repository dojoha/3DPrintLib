using System.Threading.Channels;
using PrintLib.Application.Common;
using PrintLib.Domain.Import;

namespace PrintLib.Application.Import;

public enum ImportJobState
{
    Queued,
    Running,
    Completed,
    Cancelled,
    Failed,
}

public enum ImportOutcome
{
    /// <summary>Imported, or in a dry run: would be imported.</summary>
    Imported,
    Duplicate,
    Skipped,
    Failed,

    /// <summary>The file is gone from the file system; its entry was removed, or in a dry run: would be.</summary>
    Removed,
}

public sealed record ImportEntry(string Path, ImportOutcome Outcome, Localized? Reason);

public sealed record ImportJobSnapshot(
    Guid Id,
    string RootKey,
    string Folder,
    bool DryRun,
    ImportJobState State,
    int Found,
    int Imported,
    int Duplicates,
    int Skipped,
    int Failed,
    int Removed,
    Localized? Notice,
    string? CurrentPath,
    Localized? Error,
    DateTime CreatedAtUtc,
    IReadOnlyList<ImportEntry> Entries,
    bool CancelRequested = false);

/// <summary>State of one run. Written by the worker, read by requests.</summary>
public sealed class ImportJob : IDisposable
{
    /// <summary>Counting goes on beyond this, only the list stops growing.</summary>
    public const int MaximumEntries = 2000;

    private readonly Lock _lock = new();
    private readonly List<ImportEntry> _entries = [];
    private readonly int[] _counts = new int[5];
    private readonly CancellationTokenSource _cancellation = new();
    private ImportJobState _state = ImportJobState.Queued;
    private int _found;
    private string? _currentPath;
    private Localized? _error;
    private Localized? _notice;

    public Guid Id { get; } = Guid.CreateVersion7();

    public required Guid OwnerId { get; init; }

    public required string RootKey { get; init; }

    public required string Folder { get; init; }

    public required ImportSettings Settings { get; init; }

    public required bool DryRun { get; init; }

    /// <summary>Null keeps the choice of an earlier run of the same directory.</summary>
    public bool? Rescan { get; init; }

    public required DateTime CreatedAtUtc { get; init; }

    /// <summary>
    /// Set when the user stops the run. The runner then starts no further file; files that are already being read
    /// or stored are finished first.
    /// </summary>
    public CancellationToken Cancellation => _cancellation.Token;

    public bool IsActive
    {
        get
        {
            lock (_lock)
            {
                return _state is ImportJobState.Queued or ImportJobState.Running;
            }
        }
    }

    public void Cancel()
    {
        lock (_lock)
        {
            if (_state == ImportJobState.Queued)
            {
                _state = ImportJobState.Cancelled;
            }

            _cancellation.Cancel();
        }
    }

    public bool TryStart()
    {
        lock (_lock)
        {
            if (_state != ImportJobState.Queued)
            {
                return false;
            }

            _state = ImportJobState.Running;
            return true;
        }
    }

    public void SetFound(int found)
    {
        lock (_lock)
        {
            _found = found;
        }
    }

    public void SetCurrent(string path)
    {
        lock (_lock)
        {
            _currentPath = path;
        }
    }

    public void Add(string path, ImportOutcome outcome, Localized? reason = null)
    {
        lock (_lock)
        {
            _counts[(int)outcome]++;
            if (_entries.Count < MaximumEntries)
            {
                _entries.Add(new ImportEntry(path, outcome, reason));
            }
        }
    }

    /// <summary>A remark for the user that is no error, shown with the result.</summary>
    public void SetNotice(Localized notice)
    {
        lock (_lock)
        {
            _notice = notice;
        }
    }

    public void Finish(ImportJobState state, Localized? error = null)
    {
        lock (_lock)
        {
            _state = state;
            _error = error;
            _currentPath = null;
        }
    }

    public ImportJobSnapshot Snapshot(bool withEntries)
    {
        lock (_lock)
        {
            return new ImportJobSnapshot(
                Id, RootKey, Folder, DryRun, _state, _found,
                _counts[(int)ImportOutcome.Imported], _counts[(int)ImportOutcome.Duplicate],
                _counts[(int)ImportOutcome.Skipped], _counts[(int)ImportOutcome.Failed],
                _counts[(int)ImportOutcome.Removed], _notice, _currentPath, _error, CreatedAtUtc, withEntries ? [.. _entries] : [], _cancellation.IsCancellationRequested);
        }
    }

    public void Dispose() => _cancellation.Dispose();
}

/// <summary>
/// Queue and memory of the import jobs. Jobs are not persisted: after a restart an import is started again,
/// which skips everything already imported.
/// </summary>
public sealed class ImportJobs
{
    private const int FinishedJobsPerUser = 10;

    private readonly Lock _lock = new();
    private readonly List<ImportJob> _jobs = [];
    private readonly Channel<ImportJob> _queue = Channel.CreateUnbounded<ImportJob>();

    public ChannelReader<ImportJob> Queue => _queue.Reader;

    /// <exception cref="AppException">The owner already has a job that is not finished.</exception>
    public void Enqueue(ImportJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        lock (_lock)
        {
            if (_jobs.Any(j => j.OwnerId == job.OwnerId && j.IsActive))
            {
                throw new AppException(ErrorKind.Conflict, "importRunning", "Es läuft bereits ein Import.");
            }

            foreach (var old in _jobs.Where(j => j.OwnerId == job.OwnerId)
                .OrderByDescending(j => j.CreatedAtUtc).Skip(FinishedJobsPerUser - 1).ToList())
            {
                _jobs.Remove(old);
            }

            _jobs.Add(job);
        }

        _queue.Writer.TryWrite(job);
    }

    public IReadOnlyList<ImportJob> List(Guid ownerId)
    {
        lock (_lock)
        {
            return [.. _jobs.Where(j => j.OwnerId == ownerId).OrderByDescending(j => j.CreatedAtUtc)];
        }
    }

    public ImportJob? Find(Guid ownerId, Guid id) => List(ownerId).FirstOrDefault(j => j.Id == id);
}
