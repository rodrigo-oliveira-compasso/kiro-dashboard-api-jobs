using JobsApi.Data;
using Microsoft.EntityFrameworkCore;

namespace JobsApi.Repositories;

public class SettingsReadRepository : ISettingsReadRepository
{
    private readonly AppDbContext _context;

    public SettingsReadRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<Dictionary<string, string>> GetAwsSettingsAsync(CancellationToken ct = default)
    {
        var settings = await _context.Settings
            .Where(s => s.Category == "aws")
            .Select(s => new { s.Key, s.Value })
            .ToListAsync(ct);

        return settings.ToDictionary(
            s => s.Key,
            s => s.Value,
            StringComparer.OrdinalIgnoreCase);
    }
}
