using JobsApi.Data;
using JobsApi.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace JobsApi.Repositories;

public class UsageDataRepository : IUsageDataRepository
{
    private readonly AppDbContext _context;

    public UsageDataRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<DateOnly>> GetUncachedDatesAsync(DateOnly startDate, DateOnly endDate, CancellationToken ct = default)
    {
        var cachedDates = await _context.UsageCacheMetadata
            .Where(m => m.Date >= startDate && m.Date <= endDate)
            .Select(m => m.Date)
            .ToListAsync(ct);

        var allDates = new List<DateOnly>();
        var current = startDate;
        while (current <= endDate)
        {
            allDates.Add(current);
            current = current.AddDays(1);
        }

        return allDates.Except(cachedDates).ToList();
    }

    public async Task SaveRecordsAsync(DateOnly date, List<UsageData> records, CancellationToken ct = default)
    {
        var existing = await _context.UsageData
            .Where(e => e.Date == date)
            .ToListAsync(ct);

        if (existing.Count > 0)
            _context.UsageData.RemoveRange(existing);

        if (records.Count > 0)
            _context.UsageData.AddRange(records);

        // Upsert metadata
        var metadata = await _context.UsageCacheMetadata
            .FirstOrDefaultAsync(e => e.Date == date, ct);

        if (metadata is not null)
        {
            metadata.RecordCount = records.Count;
            metadata.CachedAt = DateTime.UtcNow;
        }
        else
        {
            _context.UsageCacheMetadata.Add(new UsageCacheMetadata
            {
                Date = date,
                RecordCount = records.Count,
                CachedAt = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync(ct);
    }
}
