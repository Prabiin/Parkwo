namespace ParkingApp.Application.Common;

/// <summary>
/// The folders (key prefixes) files are stored under, and the one way to turn
/// a stored value back into an object key.
/// </summary>
public static class StorageKeys
{
    public const string FacilityImages = "facility-images";
    public const string ProfileImages = "profile-images";
    public const string LicenseImages = "license-images";
    public const string FreeParkingImages = "free-parking-images";
    public const string BannerImages = "banner-images";

    private static readonly HashSet<string> Folders = new(StringComparer.Ordinal)
    {
        FacilityImages, ProfileImages, LicenseImages, FreeParkingImages, BannerImages
    };

    /// <summary>
    /// The object key for a value stored in the database. New rows hold the key
    /// itself ("license-images/abc.png"). Older rows hold a full URL from the
    /// previous storage setup, e.g. "https://files.example.com/parkingapp/license-images/abc.png"
    /// or one with the bucket repeated; the key is everything from the known
    /// folder on, so those rows keep working whatever host or bucket they name.
    /// </summary>
    public static string? ToKey(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
            return null;

        var value = stored.Trim();
        var isUrl = Uri.TryCreate(value, UriKind.Absolute, out var uri)
                    && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

        var path = isUrl ? Uri.UnescapeDataString(uri!.AbsolutePath) : value;
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
            return null;

        var folder = Array.FindIndex(segments, Folders.Contains);
        if (folder >= 0)
            return string.Join('/', segments[folder..]);

        // Unknown folder: an old URL is path-style /{bucket}/{key}; a bare value is the key.
        return isUrl
            ? segments.Length > 1 ? string.Join('/', segments[1..]) : null
            : string.Join('/', segments);
    }
}
