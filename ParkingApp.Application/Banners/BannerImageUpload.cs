namespace ParkingApp.Application.Banners;

/// <summary>
/// The picture attached to a multipart banner form. The API layer maps the
/// IFormFile to this record; the handler validates, uploads and disposes it —
/// same shape as <c>FreeParkingImageUpload</c>.
/// </summary>
public sealed record BannerImageUpload(
    string FileName,
    string ContentType,
    long Length,
    Stream Content);
