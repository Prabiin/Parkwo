namespace ParkingApp.Application.Common.Interfaces;

/// <summary>
/// A stored file. <see cref="Key"/> is what goes into the database; clients
/// never see it directly, only the presigned link made from it by
/// <see cref="IImageUrlResolver"/>.
/// </summary>
public record StoredFile(string Key, string FileName, string ContentType, long SizeInBytes);

public interface IFileStorage
{
    /// <summary>
    /// Stores the stream under <paramref name="folder"/> (one of
    /// <see cref="StorageKeys"/>) and returns its object key.
    /// </summary>
    Task<StoredFile> SaveAsync(Stream content, string fileName, string contentType, string folder, CancellationToken cancellationToken = default);

    /// <summary>
    /// Best-effort delete of a stored file, given the value kept in the database
    /// (a key, or a full URL from older rows). No-op for a blank value.
    /// </summary>
    Task DeleteAsync(string? stored, CancellationToken cancellationToken = default);
}
