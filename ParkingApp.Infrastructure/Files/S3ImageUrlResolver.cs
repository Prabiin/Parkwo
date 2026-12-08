using Amazon.S3;
using Amazon.S3.Model;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;

namespace ParkingApp.Infrastructure.Files;

/// <summary>
/// Makes a short-lived presigned GET link for a stored file. Signing happens
/// locally (no call to S3), so it is cheap to do for every image in a list.
/// </summary>
public sealed class S3ImageUrlResolver(IAmazonS3 client, S3Settings settings) : IImageUrlResolver
{
    private readonly Protocol _protocol = S3ClientFactory.UsesHttp(settings) ? Protocol.HTTP : Protocol.HTTPS;

    public string? Resolve(string? storedUrl)
    {
        var key = StorageKeys.ToKey(storedUrl);
        if (key is null)
            return storedUrl;

        return client.GetPreSignedURL(new GetPreSignedUrlRequest
        {
            BucketName = settings.Bucket,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.AddMinutes(Math.Max(1, settings.PresignedUrlExpiryMinutes)),
            Protocol = _protocol
        });
    }
}
