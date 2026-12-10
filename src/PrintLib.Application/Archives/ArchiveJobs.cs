using System.Threading.Channels;
using PrintLib.Application.Common;
using PrintLib.Application.Import;

namespace PrintLib.Application.Archives;

public enum ArchiveTarget
{
    /// <summary>Not yet known, the archive was not read so far.</summary>
    Unknown,

    /// <summary>Only models: a folder of the library.</summary>
    Folder,

    /// <summary>Other files as well: a project.</summary>
    Project,
}

public sealed record ArchiveJobSnapshot(
    Guid Id,
    string ArchiveName,
    ImportJobState State,
    ArchiveTarget Target,
    string? TargetName,
    Guid? ProjectId,
    int Found,
    int Imported,
    int Duplicates,
    int Skipped,
    int Failed,
    string? CurrentPath,
    Localized? Error,
    IReadOnlyList<ImportEntry> Entries);

/// <summary>State of the unpacking of one archive. Written by the worker, read by requests.</summary>
public sealed class ArchiveJob
{
    /// <summary>Counting goes on beyond this, only the list stops growing.</summary>
    public const int MaximumEntries = 2000;

    private readonly Lock _lock = new();
    private readonly List<ImportEntry> _entries = [];
    private readonly int[] _counts = new int[5];
    private ImportJobState _state = ImportJobState.Queued;
    private ArchiveTarget _target;
    private string? _targetName;
    private Guid? _projectId;
    private int _found;
    private string? _currentPath;
    private Localized? _error;

    public Guid Id { get; } = Guid.CreateVersion7();

    public required Guid OwnerId { get; init; }

    public required string ArchiveName { get; init; }

    /// <summary>Where the received archive lies in the library root, until it is unpacked.</summary>
    public required string StoredPath { get; init; }

    public required DateTime CreatedAtUtc { get; init; }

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

    public void SetTarget(ArchiveTarget target, string name, Guid? projectId, int found)
    {
        lock (_lock)
        {
            _target = target;
            _targetName = name;
            _projectId = projectId;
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

    public void Finish(ImportJobState state, Localized? error = null)
    {
        lock (_lock)
        {
            _state = state;
            _error = error;
            _currentPath = null;
        }
    }

    public ArchiveJobSnapshot Snapshot(bool withEntries)
    {
        lock (_lock)
        {
            return new ArchiveJobSnapshot(
                Id, ArchiveName, _state, _target, _targetName, _projectId, _found,
                _counts[(int)ImportOutcome.Imported], _counts[(int)ImportOutcome.Duplicate],
                _counts[(int)ImportOutcome.Skipped], _counts[(int)ImportOutcome.Failed],
                _currentPath, _error, withEntries ? [.. _entries] : []);
        }
    }
}

/// <summary>Queue and memory of the archives to unpack. Not persisted: a received archive does not survive a restart.</summary>
public sealed class ArchiveJobs
{
    private const int JobsPerUser = 20;

    private readonly Lock _lock = new();
    private readonly List<ArchiveJob> _jobs = [];
    private readonly Channel<ArchiveJob> _queue = Channel.CreateUnbounded<ArchiveJob>();

    public ChannelReader<ArchiveJob> Queue => _queue.Reader;

    public void Enqueue(ArchiveJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        lock (_lock)
        {
            foreach (var old in _jobs.Where(j => j.OwnerId == job.OwnerId && !j.IsActive)
                .OrderByDescending(j => j.CreatedAtUtc).Skip(JobsPerUser - 1).ToList())
            {
                _jobs.Remove(old);
            }

            _jobs.Add(job);
        }

        _queue.Writer.TryWrite(job);
    }

    public ArchiveJob? Find(Guid ownerId, Guid id)
    {
        lock (_lock)
        {
            return _jobs.FirstOrDefault(j => j.OwnerId == ownerId && j.Id == id);
        }
    }
}
