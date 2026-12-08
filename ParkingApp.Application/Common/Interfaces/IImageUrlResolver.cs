namespace ParkingApp.Application.Common.Interfaces;

/// <summary>
/// Turns a stored file value (an object key, or a full URL from older rows)
/// into a short-lived presigned link the caller can open. The bucket itself is
/// private, so this is the only way a file reaches a client.
/// </summary>
public interface IImageUrlResolver
{
    /// <summary>A presigned link for the stored value; null/empty input is returned unchanged.</summary>
    string? Resolve(string? storedUrl);
}
