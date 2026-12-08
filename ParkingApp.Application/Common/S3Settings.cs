namespace ParkingApp.Application.Configuration;

/// <summary>
/// The S3 bucket every uploaded file lives in. The bucket stays private:
/// clients only ever get short-lived presigned links.
/// </summary>
public class S3Settings
{
    public const string SectionName = "S3";

    /// <summary>
    /// S3 host, e.g. "s3.ap-southeast-2.amazonaws.com" (a scheme is allowed
    /// but not needed). Any S3-compatible host works too.
    /// </summary>
    public string Endpoint { get; set; } = default!;

    public string AccessKey { get; set; } = default!;
    public string SecretKey { get; set; } = default!;
    public string Bucket { get; set; } = "parkingapp";

    /// <summary>HTTPS when true. Only matters for a non-AWS endpoint; AWS is always HTTPS.</summary>
    public bool UseSsl { get; set; } = true;

    /// <summary>
    /// Signing region. Optional: when blank it is read from an AWS endpoint
    /// ("s3.ap-southeast-2.amazonaws.com" gives "ap-southeast-2").
    /// </summary>
    public string? Region { get; set; }

    /// <summary>How long a presigned link stays valid.</summary>
    public int PresignedUrlExpiryMinutes { get; set; } = 60;
}
