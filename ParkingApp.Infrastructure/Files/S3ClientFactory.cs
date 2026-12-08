using System.Text.RegularExpressions;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using ParkingApp.Application.Configuration;

namespace ParkingApp.Infrastructure.Files;

/// <summary>Builds the S3 client from <see cref="S3Settings"/>.</summary>
public static partial class S3ClientFactory
{
    public static IAmazonS3 Create(S3Settings settings)
    {
        var (host, isAws) = ParseEndpoint(settings.Endpoint);
        var region = ResolveRegion(settings.Region, host);

        var config = new AmazonS3Config
        {
            // Only send checksums S3 requires: not every S3-compatible host
            // supports the newer default ones.
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
        };

        if (isAws)
        {
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(region);
        }
        else
        {
            config.ServiceURL = $"{(settings.UseSsl ? "https" : "http")}://{host}";
            config.AuthenticationRegion = region;
            config.ForcePathStyle = true;
        }

        return new AmazonS3Client(new BasicAWSCredentials(settings.AccessKey, settings.SecretKey), config);
    }

    /// <summary>Presigned links use plain http only for a non-AWS host without SSL.</summary>
    public static bool UsesHttp(S3Settings settings)
        => !settings.UseSsl && !ParseEndpoint(settings.Endpoint).IsAws;

    public static (string Host, bool IsAws) ParseEndpoint(string endpoint)
    {
        var host = endpoint.Trim();
        var scheme = host.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0)
            host = host[(scheme + 3)..];
        host = host.TrimEnd('/');

        return (host, host.EndsWith(".amazonaws.com", StringComparison.OrdinalIgnoreCase));
    }

    public static string ResolveRegion(string? configured, string host)
    {
        if (!string.IsNullOrWhiteSpace(configured))
            return configured.Trim();

        var match = AwsRegionInHost().Match(host);
        return match.Success ? match.Groups[1].Value : "us-east-1";
    }

    // s3.ap-southeast-2.amazonaws.com, s3-ap-southeast-2.amazonaws.com
    [GeneratedRegex(@"^s3[.-]([a-z0-9-]+)\.amazonaws\.com$", RegexOptions.IgnoreCase)]
    private static partial Regex AwsRegionInHost();
}
