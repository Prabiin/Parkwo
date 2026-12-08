using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Logging;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;

namespace ParkingApp.Infrastructure.Files;

/// <summary>
/// Stores uploads in a private S3 bucket. Only the object key goes into the
/// database; clients get presigned links from <see cref="S3ImageUrlResolver"/>.
/// </summary>
public sealed class S3FileStorage(IAmazonS3 client, S3Settings settings, ILogger<S3FileStorage> logger)
    : IFileStorage
{
    public async Task<StoredFile> SaveAsync(
        Stream content, string fileName, string contentType, string folder, CancellationToken cancellationToken = default)
    {
        var key = $"{folder.Trim().Trim('/')}/{Guid.NewGuid():N}{Path.GetExtension(fileName).ToLowerInvariant()}";

        // S3 needs the length up front; copy streams that cannot report it.
        MemoryStream? buffer = null;
        try
        {
            Stream upload;
            if (content.CanSeek)
            {
                content.Position = 0;
                upload = content;
            }
            else
            {
                buffer = new MemoryStream();
                await content.CopyToAsync(buffer, cancellationToken);
                buffer.Position = 0;
                upload = buffer;
            }

            var size = upload.Length;

            await client.PutObjectAsync(new PutObjectRequest
            {
                BucketName = settings.Bucket,
                Key = key,
                InputStream = upload,
                ContentType = contentType,
                AutoCloseStream = false
            }, cancellationToken);

            return new StoredFile(key, Path.GetFileName(fileName), contentType, size);
        }
        finally
        {
            buffer?.Dispose();
        }
    }

    public async Task DeleteAsync(string? stored, CancellationToken cancellationToken = default)
    {
        var key = StorageKeys.ToKey(stored);
        if (key is null)
            return;

        try
        {
            await client.DeleteObjectAsync(settings.Bucket, key, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Best effort: the row no longer points at the file either way.
            logger.LogWarning(ex, "Could not delete stored file '{Key}'.", key);
        }
    }
}
