using System.Security.Cryptography;
using System.Text;
using PrintLib.Application.Common;
using PrintLib.Application.Storage;
using PrintLib.Domain.Library;

namespace PrintLib.Application.Library;

public sealed record ShareInfo(Guid Id, DateTime CreatedAtUtc, DateTime? ExpiresAtUtc);

public sealed record CreateShareRequest(int? ExpiresInDays);

public sealed record CreatedShare(ShareInfo Share, string Token);

/// <summary>What a person with the link may see: the model, but not the notes, history or photos of the owner.</summary>
public sealed record SharedModel(
    Guid FileId,
    string Name,
    string Description,
    ModelFormat Format,
    long SizeBytes,
    string FileName,
    IReadOnlyList<string> Tags,
    Dimensions? Dimensions,
    PrintSettings PrintSettings,
    string Author,
    string SourceUrl,
    string License,
    bool HasThumbnail,
    string? ThumbnailVersion);

public interface IFileShareRepository
{
    Task<IReadOnlyList<ModelShare>> ListAsync(Guid fileId, CancellationToken cancellationToken);

    Task<ModelShare?> FindAsync(Guid fileId, Guid shareId, CancellationToken cancellationToken);

    Task<ModelShare?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>The file of a link, whoever owns it.</summary>
    Task<LibraryFile?> FindFileAsync(Guid fileId, CancellationToken cancellationToken);

    void Add(ModelShare share);

    void Remove(ModelShare share);

    Task SaveAsync(CancellationToken cancellationToken);
}

/// <summary>Links for reading single models without an account.</summary>
public sealed class FileShareService(
    IFileShareRepository shares, ILibraryRepository library, IFileStorage storage, IThumbnailStore thumbnails,
    ICurrentUser currentUser, TimeProvider time)
{
    public const int MaximumDays = 365;
    public const int DefaultDays = 30;
    public const int MaximumPerFile = 10;

    private Guid Owner => currentUser.Id;

    public async Task<IReadOnlyList<ShareInfo>> ListAsync(Guid fileId, CancellationToken cancellationToken)
    {
        await EnsureFileAsync(fileId, cancellationToken);
        var now = time.GetUtcNow().UtcDateTime;
        return [.. (await shares.ListAsync(fileId, cancellationToken))
            .Where(s => s.ExpiresAtUtc is null || s.ExpiresAtUtc > now)
            .Select(s => new ShareInfo(s.Id, s.CreatedAtUtc, s.ExpiresAtUtc))];
    }

    public async Task<CreatedShare> CreateAsync(Guid fileId, CreateShareRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await EnsureFileAsync(fileId, cancellationToken);
        if (request.ExpiresInDays is { } days and (<= 0 or > MaximumDays))
        {
            throw new AppException(ErrorKind.Invalid, "shareDays", $"Die Gültigkeit muss zwischen 1 und {MaximumDays} Tagen liegen.", new { max = MaximumDays });
        }

        if ((await ListAsync(fileId, cancellationToken)).Count >= MaximumPerFile)
        {
            throw new AppException(ErrorKind.Invalid, "tooManyShares", $"Höchstens {MaximumPerFile} Links je Modell.", new { max = MaximumPerFile });
        }

        var token = Base64Url(RandomNumberGenerator.GetBytes(32));
        var now = time.GetUtcNow().UtcDateTime;
        var share = new ModelShare
        {
            FileId = fileId,
            TokenHash = Hash(token),
            CreatedAtUtc = now,
            ExpiresAtUtc = request.ExpiresInDays is { } d ? now.AddDays(d) : null,
        };
        shares.Add(share);
        await shares.SaveAsync(cancellationToken);
        return new CreatedShare(new ShareInfo(share.Id, share.CreatedAtUtc, share.ExpiresAtUtc), token);
    }

    public async Task RevokeAsync(Guid fileId, Guid shareId, CancellationToken cancellationToken)
    {
        await EnsureFileAsync(fileId, cancellationToken);
        if (await shares.FindAsync(fileId, shareId, cancellationToken) is { } share)
        {
            shares.Remove(share);
            await shares.SaveAsync(cancellationToken);
        }
    }

    /// <summary>For a person without an account. Unknown, expired and withdrawn links all look the same.</summary>
    public async Task<SharedModel> ViewAsync(string token, CancellationToken cancellationToken)
    {
        var file = await ResolveAsync(token, cancellationToken);
        return new SharedModel(
            file.Id,
            file.Name,
            file.Description,
            file.Format,
            file.SizeBytes,
            FileName(file),
            [.. file.Tags.Select(t => t.Name).Order()],
            file.Dimensions,
            file.PrintSettings,
            file.Author,
            file.SourceUrl,
            file.License,
            file.ThumbnailVersion is not null,
            file.ThumbnailVersion);
    }

    public async Task<(Stream Content, string FileName)> OpenContentAsync(string token, CancellationToken cancellationToken)
    {
        var file = await ResolveAsync(token, cancellationToken);
        var stream = storage.OpenRead(file.RootKey, file.RelativePath)
            ?? throw new AppException(ErrorKind.NotFound, "shareNotFound", "Dieser Link ist nicht (mehr) gültig.");
        return (stream, FileName(file));
    }

    public async Task<Stream?> OpenThumbnailAsync(string token, CancellationToken cancellationToken)
    {
        var file = await ResolveAsync(token, cancellationToken);
        return file.ThumbnailVersion is not null ? thumbnails.OpenRead(file.Id) : null;
    }

    private async Task<LibraryFile> ResolveAsync(string token, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        if (!string.IsNullOrEmpty(token) && token.Length <= 100
            && await shares.FindByTokenHashAsync(Hash(token), cancellationToken) is { } share
            && (share.ExpiresAtUtc is null || share.ExpiresAtUtc > now)
            && await shares.FindFileAsync(share.FileId, cancellationToken) is { Status: not FileStatus.Missing } file)
        {
            return file;
        }

        throw new AppException(ErrorKind.NotFound, "shareNotFound", "Dieser Link ist nicht (mehr) gültig.");
    }

    private static string FileName(LibraryFile file) => file.RelativePath[(file.RelativePath.LastIndexOf('/') + 1)..];

    internal static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private async Task EnsureFileAsync(Guid fileId, CancellationToken cancellationToken)
    {
        if (await library.FindAsync(Owner, fileId, cancellationToken) is null)
        {
            throw new AppException(ErrorKind.NotFound, "fileNotFound", "Datei nicht gefunden.");
        }
    }
}
