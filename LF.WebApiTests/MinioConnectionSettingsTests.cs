using LF.Infrastructure.Services.Storage;

namespace LF.WebApiTests;

public class MinioConnectionSettingsTests
{
    [Fact]
    public void Parse_BareUrl_SetsEndpointWithoutCredentials()
    {
        var settings = MinioConnectionSettings.Parse("http://localhost:9000");

        Assert.Equal(new Uri("http://localhost:9000"), settings.Endpoint);
        Assert.Null(settings.AccessKey);
        Assert.Null(settings.SecretKey);
        Assert.False(settings.UseSsl);
    }

    [Fact]
    public void Parse_KeyValueConnectionString_SetsEndpointAndCredentials()
    {
        var settings = MinioConnectionSettings.Parse("Endpoint=http://minio:9000/;AccessKey=lf;SecretKey=s3cret");

        Assert.Equal(new Uri("http://minio:9000/"), settings.Endpoint);
        Assert.Equal("lf", settings.AccessKey);
        Assert.Equal("s3cret", settings.SecretKey);
        Assert.False(settings.UseSsl);
    }

    [Theory]
    [InlineData("UseSsl=true", true)]
    [InlineData("UseSsl=false", false)]
    [InlineData("UseSsl=not-a-bool", false)]
    public void Parse_UseSslKey_IsTrueOnlyForTrue(string useSslValue, bool expected)
    {
        var settings = MinioConnectionSettings.Parse($"Endpoint=https://minio:9000;AccessKey=lf;SecretKey=s3cret;{useSslValue}");

        Assert.Equal(expected, settings.UseSsl);
    }

    [Theory]
    [InlineData("Endpoint=http://minio:9000;AccessKey=;SecretKey=s3cret")]
    [InlineData("Endpoint=http://minio:9000;AccessKey=lf")]
    [InlineData("Endpoint=http://minio:9000")]
    public void Parse_IncompleteCredentials_LeavesClientAnonymous(string connectionString)
    {
        var settings = MinioConnectionSettings.Parse(connectionString);

        Assert.Null(settings.AccessKey);
        Assert.Null(settings.SecretKey);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("AccessKey=lf;SecretKey=s3cret")]
    [InlineData("Endpoint=not-a-url")]
    public void Parse_MissingEndpoint_Throws(string? connectionString)
    {
        Assert.Throws<InvalidOperationException>(() => MinioConnectionSettings.Parse(connectionString));
    }
}
