using JobsApi.Data;
using JobsApi.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace JobsApi.Jobs;

/// <summary>
/// Development-only job that generates a large volume of realistic fake data
/// for performance testing. Populates professionals, squads, squad assignments,
/// and usage_data between 2026-01-01 and yesterday.
/// Triggered manually via Hangfire Dashboard — does NOT run automatically.
/// </summary>
public class SeedDevelopmentDataJob
{
    private readonly AppDbContext _context;
    private readonly ILogger<SeedDevelopmentDataJob> _logger;

    private static readonly string[] FirstNames = [
        "Lucas", "Gabriel", "Matheus", "Pedro", "Rafael", "Thiago", "Bruno",
        "Felipe", "Leonardo", "Rodrigo", "André", "Gustavo", "Diego", "Marcos",
        "Daniel", "Vinícius", "Carlos", "Eduardo", "Henrique", "João",
        "Ana", "Maria", "Juliana", "Fernanda", "Camila", "Larissa", "Beatriz",
        "Amanda", "Isabela", "Carolina", "Mariana", "Letícia", "Gabriela",
        "Natália", "Renata", "Priscila", "Tatiane", "Vanessa", "Bruna", "Aline"
    ];

    private static readonly string[] LastNames = [
        "Silva", "Santos", "Oliveira", "Souza", "Pereira", "Costa", "Rodrigues",
        "Almeida", "Nascimento", "Lima", "Araújo", "Fernandes", "Carvalho",
        "Gomes", "Martins", "Rocha", "Ribeiro", "Alves", "Monteiro", "Barros",
        "Freitas", "Barbosa", "Pinto", "Moura", "Cavalcanti", "Dias", "Castro",
        "Campos", "Cardoso", "Teixeira"
    ];

    private static readonly string[] SquadNames = [
        "Platform Engineering", "Data Analytics", "Mobile Squad", "Cloud Infrastructure",
        "Security Team", "DevOps", "Frontend Chapter", "Backend Chapter",
        "Machine Learning", "QA Automation", "Product Discovery", "Growth Engineering",
        "Payments", "Notifications", "Search & Recommendations", "Core API"
    ];

    private static readonly string[] ClientTypes = ["IDE", "CLI", "Web", "API"];
    private static readonly string[] SubscriptionTiers = ["Free", "Pro", "Enterprise"];

    public SeedDevelopmentDataJob(AppDbContext context, ILogger<SeedDevelopmentDataJob> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task ExecuteAsync()
    {
        _logger.LogInformation("SeedDevelopmentDataJob started. Generating fake data...");

        var random = new Random(42); // Fixed seed for reproducibility
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var startDate = new DateOnly(2026, 1, 1);
        var endDate = today.AddDays(-1);
        var totalDays = endDate.DayNumber - startDate.DayNumber + 1;

        // --- 1. Create 50 professionals ---
        _logger.LogInformation("Creating professionals...");
        var professionals = new List<ProfessionalSeed>();

        for (int i = 0; i < 50; i++)
        {
            var firstName = FirstNames[random.Next(FirstNames.Length)];
            var lastName = LastNames[random.Next(LastNames.Length)];
            var name = $"{firstName} {lastName}";
            var email = $"{firstName.ToLower()}.{lastName.ToLower()}{i}@aircompany.ai";
            var awsUserId = Guid.NewGuid().ToString();

            professionals.Add(new ProfessionalSeed(Guid.NewGuid(), awsUserId, name, email));
        }

        // Insert professionals (skip existing by email)
        await _context.Database.ExecuteSqlRawAsync("""
            DELETE FROM squad_professionals;
            DELETE FROM usage_data;
            DELETE FROM usage_cache_metadata;
            DELETE FROM professionals;
            DELETE FROM squads;
        """);

        foreach (var p in professionals)
        {
            await _context.Database.ExecuteSqlRawAsync(
                """INSERT INTO professionals ("Id", "AwsUserId", "Name", "Email", "CreatedAt") VALUES ({0}, {1}, {2}, {3}, {4})""",
                p.Id, p.AwsUserId, p.Name, p.Email, DateTime.UtcNow);
        }

        _logger.LogInformation("Created {Count} professionals.", professionals.Count);

        // --- 2. Create 16 squads ---
        _logger.LogInformation("Creating squads...");
        var squads = new List<SquadSeed>();

        foreach (var squadName in SquadNames)
        {
            squads.Add(new SquadSeed(Guid.NewGuid(), squadName, $"Squad responsável por {squadName}"));
        }

        foreach (var s in squads)
        {
            await _context.Database.ExecuteSqlRawAsync(
                """INSERT INTO squads ("Id", "Name", "Description", "CreatedAt") VALUES ({0}, {1}, {2}, {3})""",
                s.Id, s.Name, s.Description, DateTime.UtcNow);
        }

        _logger.LogInformation("Created {Count} squads.", squads.Count);

        // --- 3. Assign professionals to squads (each in 1-3 squads) ---
        _logger.LogInformation("Assigning professionals to squads...");
        int assignments = 0;

        foreach (var p in professionals)
        {
            var numSquads = random.Next(1, 4); // 1 to 3 squads
            var assignedSquads = squads.OrderBy(_ => random.Next()).Take(numSquads).ToList();

            foreach (var s in assignedSquads)
            {
                await _context.Database.ExecuteSqlRawAsync(
                    """INSERT INTO squad_professionals ("SquadId", "ProfessionalId", "AssignedAt") VALUES ({0}, {1}, {2})""",
                    s.Id, p.Id, DateTime.UtcNow);
                assignments++;
            }
        }

        _logger.LogInformation("Created {Count} squad assignments.", assignments);

        // --- 4. Generate usage_data: ~50 professionals x ~167 days = ~8,350 base records ---
        // Each professional is active on ~60-90% of days, with varying intensity
        _logger.LogInformation("Generating usage data ({TotalDays} days, {ProfCount} professionals)...", totalDays, professionals.Count);

        var usageRecords = new List<UsageData>();
        var batchSize = 5000;
        int totalRecords = 0;

        foreach (var prof in professionals)
        {
            // Each professional has a base activity level (60-95% of days active)
            var activityRate = 0.6 + random.NextDouble() * 0.35;
            var tier = SubscriptionTiers[random.Next(SubscriptionTiers.Length)];
            var preferredClient = ClientTypes[random.Next(ClientTypes.Length)];

            var currentDate = startDate;
            while (currentDate <= endDate)
            {
                // Skip some days based on activity rate
                if (random.NextDouble() > activityRate)
                {
                    currentDate = currentDate.AddDays(1);
                    continue;
                }

                // Generate 1-3 records per active day (different client types)
                var sessionsToday = random.Next(1, 4);
                for (int s = 0; s < sessionsToday; s++)
                {
                    var clientType = s == 0 ? preferredClient : ClientTypes[random.Next(ClientTypes.Length)];
                    var conversations = random.Next(1, 25);
                    var messages = conversations * random.Next(3, 15);
                    var creditsUsed = Math.Round(conversations * (0.5 + random.NextDouble() * 2.5), 2);
                    var overageEnabled = tier == "Enterprise";
                    var overageCredits = overageEnabled && random.NextDouble() > 0.7
                        ? Math.Round(random.NextDouble() * 5, 2) : 0;

                    usageRecords.Add(new UsageData
                    {
                        Id = Guid.NewGuid(),
                        Date = currentDate,
                        UserId = prof.AwsUserId,
                        ClientType = clientType,
                        ChatConversations = conversations,
                        CreditsUsed = creditsUsed,
                        OverageCap = overageEnabled ? 50.0 : 0,
                        OverageCreditsUsed = overageCredits,
                        OverageEnabled = overageEnabled,
                        ProfileId = $"profile-{prof.Id.ToString()[..8]}",
                        SubscriptionTier = tier,
                        TotalMessages = messages,
                        CachedAt = DateTime.UtcNow
                    });
                }

                currentDate = currentDate.AddDays(1);
            }

            // Batch insert to avoid memory pressure
            if (usageRecords.Count >= batchSize)
            {
                _context.UsageData.AddRange(usageRecords);
                await _context.SaveChangesAsync();
                totalRecords += usageRecords.Count;
                _logger.LogInformation("Inserted batch: {Total} records so far...", totalRecords);
                usageRecords.Clear();
            }
        }

        // Insert remaining
        if (usageRecords.Count > 0)
        {
            _context.UsageData.AddRange(usageRecords);
            await _context.SaveChangesAsync();
            totalRecords += usageRecords.Count;
        }

        _logger.LogInformation("Generated {Count} usage_data records total.", totalRecords);

        // --- 5. Update usage_cache_metadata for all dates ---
        _logger.LogInformation("Updating cache metadata...");

        var dateCounts = await _context.UsageData
            .GroupBy(u => u.Date)
            .Select(g => new { Date = g.Key, Count = g.Count() })
            .ToListAsync();

        foreach (var dc in dateCounts)
        {
            _context.UsageCacheMetadata.Add(new UsageCacheMetadata
            {
                Date = dc.Date,
                RecordCount = dc.Count,
                CachedAt = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "SeedDevelopmentDataJob completed. Professionals: {Profs}, Squads: {Squads}, Assignments: {Assigns}, Usage records: {Records}, Days: {Days}",
            professionals.Count, squads.Count, assignments, totalRecords, dateCounts.Count);
    }

    private record ProfessionalSeed(Guid Id, string AwsUserId, string Name, string Email);
    private record SquadSeed(Guid Id, string Name, string Description);
}
