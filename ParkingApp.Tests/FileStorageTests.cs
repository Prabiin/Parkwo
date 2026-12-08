using ParkingApp.Application.Common;
using ParkingApp.Application.Configuration;
using ParkingApp.Infrastructure.Files;

namespace ParkingApp.Tests;

/// <summary>
/// Files live in a private S3 bucket. New rows store the object key; older rows
/// store a full URL from the previous storage setup. Both must resolve to the
/// same object, and clients only ever get a presigned link.
/// </summary>
public class FileStorageTests
{
    [Theory]
    [InlineData("license-images/abc.png", "license-images/abc.png")]
    [InlineData("/license-images/abc.png", "license-images/abc.png")]
    [InlineData("https://files.parkwo.example.com/parkingapp/license-images/abc.png", "license-images/abc.png")]
    [InlineData("http://localhost:9000/parkingapp/facility-images/f1.jpg", "facility-images/f1.jpg")]
    [InlineData("http://localhost:9000/parkingapp/parkingapp/profile-images/p.jpeg", "profile-images/p.jpeg")]
    [InlineData("https://api.parkwo.example.com/parkingapp/free-parking-images/x.png", "free-parking-images/x.png")]
    [InlineData("https://files.parkwo.example.com/old-bucket/banner-images/b.png", "banner-images/b.png")]
    [InlineData("https://files.parkwo.example.com/parkingapp/other/z.png", "other/z.png")]
    public void A_stored_value_resolves_to_its_object_key(string stored, string expectedKey)
        => Assert.Equal(expectedKey, StorageKeys.ToKey(stored));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("https://files.parkwo.example.com/")]
    public void Blank_values_have_no_key(string? stored)
        => Assert.Null(StorageKeys.ToKey(stored));

    private static S3ImageUrlResolver Resolver(S3Settings? settings = null)
    {
        settings ??= new S3Settings
        {
            Endpoint = "s3.ap-southeast-2.amazonaws.com",
            AccessKey = "test-access",
            SecretKey = "test-secret",
            Bucket = "parkingapp",
            UseSsl = true,
            PresignedUrlExpiryMinutes = 30
        };
        return new S3ImageUrlResolver(S3ClientFactory.Create(settings), settings);
    }

    [Fact]
    public void A_key_becomes_a_presigned_https_link_to_the_same_bucket()
    {
        var url = Resolver().Resolve("license-images/abc.png");

        Assert.NotNull(url);
        Assert.StartsWith("https://", url);
        Assert.Contains("parkingapp", url);
        Assert.Contains("license-images/abc.png", url);
        Assert.Contains("ap-southeast-2", url);
        Assert.Contains("X-Amz-Signature=", url);
        Assert.Contains("X-Amz-Expires=1800", url);
    }

    [Fact]
    public void An_old_full_url_is_signed_for_the_same_object()
    {
        var url = Resolver().Resolve("https://parkingapp.s3.ap-southeast-2.amazonaws.com/parkingapp/license-images/abc.png");

        Assert.NotNull(url);
        Assert.Contains("license-images/abc.png", url);
        Assert.Contains("parkingapp.s3.ap-southeast-2.amazonaws.com/license-images/abc.png?", url);
        Assert.Contains("X-Amz-Signature=", url);
    }

    [Fact]
    public void A_non_aws_endpoint_without_ssl_is_signed_path_style_over_http()
    {
        var settings = new S3Settings
        {
            Endpoint = "192.168.1.10:9000",
            AccessKey = "test-access",
            SecretKey = "test-secret",
            Bucket = "parkingapp",
            UseSsl = false
        };

        var url = Resolver(settings).Resolve("profile-images/p.jpeg");

        Assert.NotNull(url);
        Assert.StartsWith("http://192.168.1.10:9000/parkingapp/profile-images/p.jpeg", url);
    }

    [Theory]
    [InlineData(null, "s3.ap-southeast-2.amazonaws.com", "ap-southeast-2")]
    [InlineData(null, "https://s3.ap-south-1.amazonaws.com/", "ap-south-1")]
    [InlineData(null, "s3-eu-west-1.amazonaws.com", "eu-west-1")]
    [InlineData(null, "s3.amazonaws.com", "us-east-1")]
    [InlineData("ap-south-1", "s3.amazonaws.com", "ap-south-1")]
    [InlineData(null, "files.example.com:9000", "us-east-1")]
    public void The_signing_region_comes_from_settings_or_the_endpoint(string? configured, string endpoint, string expected)
        => Assert.Equal(expected, S3ClientFactory.ResolveRegion(configured, S3ClientFactory.ParseEndpoint(endpoint).Host));

    [Fact]
    public void Blank_values_are_returned_unchanged()
    {
        Assert.Null(Resolver().Resolve(null));
        Assert.Equal("", Resolver().Resolve(""));
    }
}
