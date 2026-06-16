using Amazon.S3;
using Amazon.S3.Model;
using JobsApi.Models.Domain;
using JobsApi.Models.Entities;
using JobsApi.Repositories;
using JobsApi.Services;

namespace JobsApi.Jobs;

public class SyncUsageDataJob
{
    private readonly S3ClientFactory _s3Factory;
    private readonly UsageDataParser _parser;
    private readonly IUsageDataRepository _repository;
    private readonly ILogger<SyncUsageDataJob> _logger;

    public SyncUsageDataJob(
        S3ClientFactory s3Factory,
        UsageDataParser parser,
        IUsageDataRepository repository,
        ILogger<SyncUsageDataJob> logger)
    {
        _s3Factory = s3Factory;
        _parser = parser;
        _repository = repository;
        _logger = logger;
    }

    /// <summary>
    /// Syncs usage data from S3 to the local database.
    /// Only processes dates that haven't been cached yet (backfill + incremental).
    /// </summary>
    public async Task ExecuteAsync()
    {
        _logger.LogInformation("SyncUsageDataJob started.");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var startDate = today.AddDays(-90); // Backfill last 90 days
        var endDate = today.AddDays(-1); // Up to yesterday

        var uncachedDates = await _repository.GetUncachedDatesAsync(startDate, endDate);

        if (uncachedDates.Count == 0)
        {
            _logger.LogInformation("All dates are already cached. Nothing to sync.");
            return;
        }

        _logger.LogInformation("Found {Count} uncached dates to sync.", uncachedDates.Count);

        var (s3Client, awsOptions) = await _s3Factory.CreateAsync();
        var bucketName = awsOptions.BucketName;
        var basePrefix = $"kiro-developer-data/AWSLogs/{awsOptions.AccountId}/KiroLogs/user_report/{awsOptions.Region}/";

        if (string.IsNullOrEmpty(bucketName))
        {
            _logger.LogWarning("AWS BucketName is not configured. Aborting sync.");
            return;
        }

        // List all CSV keys
        var allKeys = await ListAllCsvKeysAsync(s3Client, bucketName, basePrefix);
        _logger.LogInformation("Found {Count} CSV files in S3.", allKeys.Count);

        foreach (var date in uncachedDates)
        {
            try
            {
                var keysForDate = FilterKeysByDate(allKeys, date);

                var records = new List<UsageRecord>();
                foreach (var key in keysForDate)
                {
                    var content = await GetObjectContentAsync(s3Client, bucketName, key);
                    if (content is not null)
                    {
                        records.AddRange(_parser.ParseCsv(content, key));
                    }
                }

                // Filter to exact date (in case key date extraction is approximate)
                records = records.Where(r => r.Date == date).ToList();

                var entities = records.Select(r => new UsageData
                {
                    Id = Guid.NewGuid(),
                    Date = r.Date,
                    UserId = r.UserId,
                    ClientType = r.ClientType,
                    ChatConversations = r.ChatConversations,
                    CreditsUsed = r.CreditsUsed,
                    OverageCap = r.OverageCap,
                    OverageCreditsUsed = r.OverageCreditsUsed,
                    OverageEnabled = r.OverageEnabled,
                    ProfileId = r.ProfileId,
                    SubscriptionTier = r.SubscriptionTier,
                    TotalMessages = r.TotalMessages,
                    CachedAt = DateTime.UtcNow
                }).ToList();

                await _repository.SaveRecordsAsync(date, entities);
                _logger.LogInformation("Synced {Count} records for {Date}.", entities.Count, date);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error syncing data for {Date}. Skipping.", date);
            }
        }

        _logger.LogInformation("SyncUsageDataJob completed.");
    }

    private async Task<List<string>> ListAllCsvKeysAsync(IAmazonS3 s3Client, string bucketName, string prefix)
    {
        var keys = new List<string>();
        string? continuationToken = null;

        do
        {
            var request = new ListObjectsV2Request
            {
                BucketName = bucketName,
                Prefix = prefix,
                MaxKeys = 1000,
                ContinuationToken = continuationToken
            };

            var response = await s3Client.ListObjectsV2Async(request);

            foreach (var obj in response.S3Objects)
            {
                if (obj.Key.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                    keys.Add(obj.Key);
            }

            continuationToken = response.IsTruncated == true ? response.NextContinuationToken : null;
        } while (continuationToken is not null);

        return keys;
    }

    private static List<string> FilterKeysByDate(List<string> keys, DateOnly date)
    {
        return keys.Where(key =>
        {
            var extracted = ExtractDateFromKey(key);
            return extracted.HasValue && extracted.Value == date;
        }).ToList();
    }

    private static DateOnly? ExtractDateFromKey(string key)
    {
        var parts = key.Split('/');
        for (int i = 0; i < parts.Length - 3; i++)
        {
            if (parts[i] == "us-east-1" &&
                int.TryParse(parts[i + 1], out var year) &&
                int.TryParse(parts[i + 2], out var month) &&
                int.TryParse(parts[i + 3], out var day))
            {
                try { return new DateOnly(year, month, day); }
                catch { return null; }
            }
        }
        return null;
    }

    private async Task<string?> GetObjectContentAsync(IAmazonS3 s3Client, string bucketName, string key)
    {
        try
        {
            var response = await s3Client.GetObjectAsync(new GetObjectRequest { BucketName = bucketName, Key = key });
            using var reader = new StreamReader(response.ResponseStream);
            return await reader.ReadToEndAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reading S3 object {Key}.", key);
            return null;
        }
    }
}
