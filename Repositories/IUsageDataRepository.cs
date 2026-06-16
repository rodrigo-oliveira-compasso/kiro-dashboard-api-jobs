using JobsApi.Models.Entities;

namespace JobsApi.Repositories;

public interface IUsageDataRepository
{
    Task<List<DateOnly>> GetUncachedDatesAsync(DateOnly startDate, DateOnly endDate, CancellationToken ct = default);
    Task SaveRecordsAsync(DateOnly date, List<UsageData> records, CancellationToken ct = default);
}
