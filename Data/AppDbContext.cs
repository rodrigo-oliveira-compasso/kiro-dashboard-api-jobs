using JobsApi.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace JobsApi.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<UsageData> UsageData => Set<UsageData>();
    public DbSet<UsageCacheMetadata> UsageCacheMetadata => Set<UsageCacheMetadata>();
    public DbSet<SettingReadModel> Settings => Set<SettingReadModel>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<UsageData>(entity =>
        {
            entity.ToTable("usage_data");
            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.CachedAt).HasDefaultValueSql("now()");
            entity.HasIndex(e => e.Date);
            entity.HasIndex(e => new { e.Date, e.UserId });
        });

        modelBuilder.Entity<UsageCacheMetadata>(entity =>
        {
            entity.ToTable("usage_cache_metadata");
            entity.HasKey(e => e.Date);
            entity.Property(e => e.CachedAt).HasDefaultValueSql("now()");
        });

        modelBuilder.Entity<SettingReadModel>(entity =>
        {
            entity.HasIndex(e => new { e.Category, e.Key }).IsUnique();
        });
    }
}
