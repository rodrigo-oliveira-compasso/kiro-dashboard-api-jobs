using Amazon.S3;
using JobsApi.Configuration;
using JobsApi.Repositories;

namespace JobsApi.Services;

public class S3ClientFactory
{
    private readonly ISettingsReadRepository _settingsRepository;
    private readonly ILogger<S3ClientFactory> _logger;

    public S3ClientFactory(ISettingsReadRepository settingsRepository, ILogger<S3ClientFactory> logger)
    {
        _settingsRepository = settingsRepository;
        _logger = logger;
    }

    public async Task<(IAmazonS3 Client, AwsOptions Options)> CreateAsync(CancellationToken ct = default)
    {
        var awsSettings = await _settingsRepository.GetAwsSettingsAsync(ct);

        var options = new AwsOptions
        {
            Region = awsSettings.GetValueOrDefault("Region", "us-east-1"),
            BucketName = awsSettings.GetValueOrDefault("BucketName", ""),
            AccessKey = awsSettings.GetValueOrDefault("AccessKey", ""),
            SecretKey = awsSettings.GetValueOrDefault("SecretKey", ""),
            SessionToken = awsSettings.GetValueOrDefault("SessionToken", ""),
            AccountId = awsSettings.GetValueOrDefault("AccountId", "")
        };

        var config = new AmazonS3Config
        {
            RegionEndpoint = Amazon.RegionEndpoint.GetBySystemName(options.Region),
            Timeout = TimeSpan.FromSeconds(30)
        };

        IAmazonS3 client;
        if (!string.IsNullOrEmpty(options.AccessKey) && !string.IsNullOrEmpty(options.SecretKey))
        {
            Amazon.Runtime.AWSCredentials credentials = !string.IsNullOrEmpty(options.SessionToken)
                ? new Amazon.Runtime.SessionAWSCredentials(options.AccessKey, options.SecretKey, options.SessionToken)
                : new Amazon.Runtime.BasicAWSCredentials(options.AccessKey, options.SecretKey);
            client = new AmazonS3Client(credentials, config);
        }
        else
        {
            client = new AmazonS3Client(config);
        }

        _logger.LogDebug("S3 client created for region {Region}, bucket {Bucket}", options.Region, options.BucketName);
        return (client, options);
    }
}
