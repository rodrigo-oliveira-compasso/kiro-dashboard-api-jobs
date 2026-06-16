namespace JobsApi.Repositories;

public interface ISettingsReadRepository
{
    Task<Dictionary<string, string>> GetAwsSettingsAsync(CancellationToken ct = default);
}
