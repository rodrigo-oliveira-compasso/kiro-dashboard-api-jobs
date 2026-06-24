using JobsApi.Data;
using JobsApi.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace JobsApi.Jobs;

/// <summary>
/// Development-only job that generates a large volume of realistic fake data
/// for performance testing at scale (5000 professionals).
/// Populates professionals, squads, squad assignments, and usage_data.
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
        "Natália", "Renata", "Priscila", "Tatiane", "Vanessa", "Bruna", "Aline",
        "Ricardo", "Marcelo", "Alexandre", "Fábio", "Sérgio", "Paulo", "Jorge",
        "Claudio", "Roberto", "Victor", "Hugo", "Arthur", "Caio", "Luan",
        "Igor", "Renan", "Leandro", "Murilo", "Otávio", "Samuel"
    ];

    private static readonly string[] LastNames = [
        "Silva", "Santos", "Oliveira", "Souza", "Pereira", "Costa", "Rodrigues",
        "Almeida", "Nascimento", "Lima", "Araújo", "Fernandes", "Carvalho",
        "Gomes", "Martins", "Rocha", "Ribeiro", "Alves", "Monteiro", "Barros",
        "Freitas", "Barbosa", "Pinto", "Moura", "Cavalcanti", "Dias", "Castro",
        "Campos", "Cardoso", "Teixeira", "Vieira", "Mendes", "Nunes", "Lopes",
        "Correia", "Azevedo", "Ferreira", "Melo", "Borges", "Cunha",
        "Duarte", "Fonseca", "Machado", "Andrade", "Ramos", "Pires", "Rezende",
        "Moreira", "Assis", "Tavares"
    ];

    private static readonly string[] SquadNames = [
        "Platform Engineering", "Data Analytics", "Mobile Squad", "Cloud Infrastructure",
        "Security Team", "DevOps", "Frontend Chapter", "Backend Chapter",
        "Machine Learning", "QA Automation", "Product Discovery", "Growth Engineering",
        "Payments", "Notifications", "Search & Recommendations", "Core API",
        "Identity & Access", "Observability", "Data Platform", "Developer Experience",
        "Billing", "Onboarding", "Content Management", "Customer Success Engineering",
        "Internal Tools", "Performance Engineering", "Release Engineering", "SRE",
        "API Gateway", "Event Streaming", "Real-Time Analytics", "Fraud Detection",
        "Compliance", "Integration Hub", "Mobile Infrastructure", "Design System",
        "AI/ML Platform", "Edge Computing", "IoT Platform", "Supply Chain Tech",
        "Logistics", "Fleet Management", "Route Optimization", "Warehouse Automation",
        "Partner Integrations", "Marketplace", "Pricing Engine", "Revenue Analytics",
        "Customer Data Platform", "Experimentation", "Feature Flags", "A/B Testing",
        "Email Platform", "Push Notifications", "SMS Gateway", "Chat Platform",
        "Video Streaming", "Audio Processing", "Document Processing", "OCR Engine",
        "Natural Language", "Computer Vision", "Recommendation Engine", "Personalization",
        "User Segmentation", "Campaign Manager", "Ad Tech", "Attribution",
        "Data Warehouse", "ETL Pipeline", "Data Quality", "Master Data",
        "Governance", "Privacy Engineering", "GDPR Compliance", "Data Retention",
        "Incident Management", "On-Call Platform", "Status Page", "Alerting",
        "Cost Optimization", "FinOps", "Resource Management", "Capacity Planning",
        "Network Engineering", "CDN Platform", "DNS Management", "Load Balancing",
        "Container Platform", "Service Mesh", "Secrets Management", "PKI",
        "CI/CD Platform", "Build Systems", "Artifact Management", "Test Infrastructure",
        "Developer Portal", "API Documentation", "SDK Team", "Client Libraries",
        "Auth Federation", "SSO Platform", "MFA Engine", "Token Management",
        "Audit Logging", "Forensics", "Threat Detection", "Vulnerability Management",
        "Penetration Testing", "Bug Bounty", "Security Operations", "Red Team",
        "Blue Team", "Purple Team", "Chaos Engineering", "Disaster Recovery",
        "Backup Systems", "Data Replication", "Multi-Region", "Edge Deployment",
        "Firmware", "Hardware Integration", "Sensor Data", "Telemetry",
        "Digital Twin", "Simulation", "3D Rendering", "AR/VR Platform",
        "Geospatial", "Maps Platform", "Location Services", "Geofencing",
        "Climate Tech", "Energy Management", "Carbon Tracking", "Sustainability",
        "Health Tech", "Telemedicine", "EHR Integration", "Clinical Data",
        "FinTech Core", "Banking API", "Crypto Platform", "Digital Wallet",
        "Insurance Tech", "Claims Processing", "Underwriting Engine", "Risk Modeling",
        "EdTech Platform", "Learning Management", "Assessment Engine", "Certification",
        "HR Tech", "Talent Acquisition", "Performance Management", "Workforce Planning",
        "Legal Tech", "Contract Management", "E-Discovery", "Regulatory Filing",
        "PropTech", "Property Management", "Smart Building", "Tenant Experience",
        "AgriTech", "Crop Monitoring", "Precision Agriculture", "Food Traceability",
        "RetailTech", "POS Systems", "Inventory Optimization", "Demand Forecasting"
    ];

    private static readonly string[] ClientTypes = ["IDE", "CLI", "Web", "API"];
    private static readonly string[] SubscriptionTiers = ["Pro", "Pro+", "Pro Max", "Power"];

    private const int TotalProfessionals = 1100;
    private const int BatchSize = 10000;

    public SeedDevelopmentDataJob(AppDbContext context, ILogger<SeedDevelopmentDataJob> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task ExecuteAsync()
    {
        _logger.LogInformation("SeedDevelopmentDataJob started. Generating data for {Count} professionals...", TotalProfessionals);

        var random = new Random(42);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var startDate = new DateOnly(2026, 1, 1);
        var endDate = today.AddDays(-1);
        var totalDays = endDate.DayNumber - startDate.DayNumber + 1;

        // --- Clean existing data ---
        _logger.LogInformation("Cleaning existing data...");
        await _context.Database.ExecuteSqlRawAsync("DELETE FROM squad_professionals");
        await _context.Database.ExecuteSqlRawAsync("DELETE FROM usage_data");
        await _context.Database.ExecuteSqlRawAsync("DELETE FROM usage_cache_metadata");
        await _context.Database.ExecuteSqlRawAsync("DELETE FROM professionals");
        await _context.Database.ExecuteSqlRawAsync("DELETE FROM squads");
        await _context.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS kiro_licenses (
                "Id" uuid PRIMARY KEY DEFAULT gen_random_uuid(),
                "Tier" varchar(50) NOT NULL,
                "Quantity" integer NOT NULL DEFAULT 0,
                "CreditsPerLicense" double precision NOT NULL DEFAULT 0,
                "CreatedAt" timestamp with time zone NOT NULL DEFAULT now(),
                "UpdatedAt" timestamp with time zone
            )
        """);
        await _context.Database.ExecuteSqlRawAsync("""
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_kiro_licenses_Tier" ON kiro_licenses ("Tier")
        """);
        await _context.Database.ExecuteSqlRawAsync("DELETE FROM kiro_licenses");
        _logger.LogInformation("Existing data cleaned.");

        // --- 1. Create 5000 professionals ---
        _logger.LogInformation("Creating {Count} professionals...", TotalProfessionals);
        var professionals = new List<ProfessionalSeed>(TotalProfessionals);

        for (int i = 0; i < TotalProfessionals; i++)
        {
            var firstName = FirstNames[random.Next(FirstNames.Length)];
            var lastName = LastNames[random.Next(LastNames.Length)];
            var name = $"{firstName} {lastName}";
            var email = $"{firstName.ToLower()}.{lastName.ToLower()}{i}@aircompany.ai";
            var awsUserId = Guid.NewGuid().ToString();

            professionals.Add(new ProfessionalSeed(Guid.NewGuid(), awsUserId, name, email));
        }

        // Batch insert professionals
        for (int i = 0; i < professionals.Count; i += 500)
        {
            var batch = professionals.Skip(i).Take(500);
            var values = string.Join(",\n", batch.Select(p =>
                $"('{p.Id}', '{p.AwsUserId}', '{EscapeSql(p.Name)}', '{EscapeSql(p.Email)}', now())"));

            await _context.Database.ExecuteSqlRawAsync($"""
                INSERT INTO professionals ("Id", "AwsUserId", "Name", "Email", "CreatedAt")
                VALUES {values}
            """);
        }

        _logger.LogInformation("Created {Count} professionals.", professionals.Count);

        // --- 2. Create squads ---
        _logger.LogInformation("Creating {Count} squads...", SquadNames.Length);
        var squads = new List<SquadSeed>(SquadNames.Length);

        foreach (var squadName in SquadNames)
        {
            squads.Add(new SquadSeed(Guid.NewGuid(), squadName, $"Squad responsável por {squadName}"));
        }

        var squadValues = string.Join(",\n", squads.Select(s =>
            $"('{s.Id}', '{EscapeSql(s.Name)}', '{EscapeSql(s.Description)}', now())"));

        await _context.Database.ExecuteSqlRawAsync($"""
            INSERT INTO squads ("Id", "Name", "Description", "CreatedAt")
            VALUES {squadValues}
        """);

        _logger.LogInformation("Created {Count} squads.", squads.Count);

        // --- 3. Assign professionals to squads (each in 1-4 squads) ---
        _logger.LogInformation("Assigning professionals to squads...");
        int assignments = 0;
        var assignmentBatch = new List<string>(2000);

        for (int i = 0; i < professionals.Count; i++)
        {
            var numSquads = random.Next(1, 5);
            var assignedSquads = squads.OrderBy(_ => random.Next()).Take(numSquads);

            foreach (var s in assignedSquads)
            {
                assignmentBatch.Add($"('{s.Id}', '{professionals[i].Id}', now())");
                assignments++;
            }

            if (assignmentBatch.Count >= 2000)
            {
                var batchValues = string.Join(",\n", assignmentBatch);
                await _context.Database.ExecuteSqlRawAsync($"""
                    INSERT INTO squad_professionals ("SquadId", "ProfessionalId", "AssignedAt")
                    VALUES {batchValues}
                """);
                assignmentBatch.Clear();
            }
        }

        if (assignmentBatch.Count > 0)
        {
            var batchValues = string.Join(",\n", assignmentBatch);
            await _context.Database.ExecuteSqlRawAsync($"""
                INSERT INTO squad_professionals ("SquadId", "ProfessionalId", "AssignedAt")
                VALUES {batchValues}
            """);
        }

        _logger.LogInformation("Created {Count} squad assignments.", assignments);

        // --- 4. Generate usage_data ---
        // 5000 professionals x ~167 days x ~60-95% activity x 1-3 sessions = ~1M-2M records
        _logger.LogInformation("Generating usage data ({Days} days, {Profs} professionals). This may take a few minutes...",
            totalDays, professionals.Count);

        int totalRecords = 0;
        var usageBatch = new List<string>(BatchSize);
        var tierCounts = new Dictionary<string, int>();
        foreach (var t in SubscriptionTiers) tierCounts[t] = 0;

        for (int profIdx = 0; profIdx < professionals.Count; profIdx++)
        {
            var prof = professionals[profIdx];
            var activityRate = 0.6 + random.NextDouble() * 0.35;
            var tier = SubscriptionTiers[random.Next(SubscriptionTiers.Length)];
            tierCounts[tier]++;
            var preferredClient = ClientTypes[random.Next(ClientTypes.Length)];

            var currentDate = startDate;
            while (currentDate <= endDate)
            {
                if (random.NextDouble() > activityRate)
                {
                    currentDate = currentDate.AddDays(1);
                    continue;
                }

                var sessionsToday = random.Next(1, 4);
                for (int s = 0; s < sessionsToday; s++)
                {
                    var clientType = s == 0 ? preferredClient : ClientTypes[random.Next(ClientTypes.Length)];
                    var conversations = random.Next(1, 25);
                    var messages = conversations * random.Next(3, 15);
                    var creditsUsed = Math.Round(conversations * (0.5 + random.NextDouble() * 2.5), 2);
                    var overageEnabled = tier == "Pro Max" || tier == "Power";
                    var overageCredits = overageEnabled && random.NextDouble() > 0.7
                        ? Math.Round(random.NextDouble() * 5, 2) : 0;
                    var overageCap = overageEnabled ? 50.0 : 0;

                    usageBatch.Add(
                        $"(gen_random_uuid(), '{currentDate:yyyy-MM-dd}', '{prof.AwsUserId}', '{clientType}', " +
                        $"{conversations}, {creditsUsed.ToString(System.Globalization.CultureInfo.InvariantCulture)}, " +
                        $"{overageCap.ToString(System.Globalization.CultureInfo.InvariantCulture)}, " +
                        $"{overageCredits.ToString(System.Globalization.CultureInfo.InvariantCulture)}, " +
                        $"{(overageEnabled ? "true" : "false")}, 'profile-{prof.Id.ToString()[..8]}', " +
                        $"'{tier}', {messages}, now())");
                }

                currentDate = currentDate.AddDays(1);
            }

            // Flush batch
            if (usageBatch.Count >= BatchSize)
            {
                await InsertUsageBatchAsync(usageBatch);
                totalRecords += usageBatch.Count;
                usageBatch.Clear();

                if (totalRecords % 50000 == 0)
                {
                    _logger.LogInformation("Progress: {Records} records inserted ({Percent}% professionals processed)...",
                        totalRecords, (profIdx + 1) * 100 / professionals.Count);
                }
            }
        }

        // Flush remaining
        if (usageBatch.Count > 0)
        {
            await InsertUsageBatchAsync(usageBatch);
            totalRecords += usageBatch.Count;
        }

        _logger.LogInformation("Generated {Count} usage_data records.", totalRecords);

        // --- 5. Update usage_cache_metadata ---
        _logger.LogInformation("Updating cache metadata...");

        await _context.Database.ExecuteSqlRawAsync("""
            INSERT INTO usage_cache_metadata ("Date", "RecordCount", "CachedAt")
            SELECT "Date", COUNT(*), now()
            FROM usage_data
            GROUP BY "Date"
            ON CONFLICT ("Date") DO UPDATE SET "RecordCount" = EXCLUDED."RecordCount", "CachedAt" = now()
        """);

        // --- 6. Seed kiro_licenses ---
        _logger.LogInformation("Seeding kiro_licenses table...");

        var creditsPerTier = new Dictionary<string, double>
        {
            ["Pro"] = 1000,
            ["Pro+"] = 2000,
            ["Pro Max"] = 5000,
            ["Power"] = 10000
        };

        foreach (var (tier, count) in tierCounts)
        {
            var credits = creditsPerTier.GetValueOrDefault(tier, 1000);
            await _context.Database.ExecuteSqlRawAsync($"""
                INSERT INTO kiro_licenses ("Id", "Tier", "Quantity", "CreditsPerLicense", "CreatedAt")
                VALUES (gen_random_uuid(), '{EscapeSql(tier)}', {count}, {credits.ToString(System.Globalization.CultureInfo.InvariantCulture)}, now())
            """);
        }

        _logger.LogInformation("Seeded kiro_licenses: {Tiers}", string.Join(", ", tierCounts.Select(kv => $"{kv.Key}={kv.Value}")));

        _logger.LogInformation(
            "SeedDevelopmentDataJob completed. Professionals: {Profs}, Squads: {Squads}, Assignments: {Assigns}, Usage records: {Records}",
            professionals.Count, squads.Count, assignments, totalRecords);
    }

    private async Task InsertUsageBatchAsync(List<string> batch)
    {
        var values = string.Join(",\n", batch);
        await _context.Database.ExecuteSqlRawAsync($"""
            INSERT INTO usage_data ("Id", "Date", "UserId", "ClientType", "ChatConversations",
                "CreditsUsed", "OverageCap", "OverageCreditsUsed", "OverageEnabled",
                "ProfileId", "SubscriptionTier", "TotalMessages", "CachedAt")
            VALUES {values}
        """);
    }

    private static string EscapeSql(string value) => value.Replace("'", "''");

    private record ProfessionalSeed(Guid Id, string AwsUserId, string Name, string Email);
    private record SquadSeed(Guid Id, string Name, string Description);
}
