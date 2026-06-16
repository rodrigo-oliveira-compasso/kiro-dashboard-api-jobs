using System.Globalization;
using JobsApi.Models.Domain;

namespace JobsApi.Services;

public class UsageDataParser
{
    private readonly ILogger<UsageDataParser> _logger;

    public UsageDataParser(ILogger<UsageDataParser> logger)
    {
        _logger = logger;
    }

    public List<UsageRecord> ParseCsv(string csvContent, string fileKey)
    {
        var records = new List<UsageRecord>();

        if (string.IsNullOrWhiteSpace(csvContent))
            return records;

        var lines = csvContent.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2)
            return records;

        var header = ParseCsvLine(lines[0]);
        var columnMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < header.Length; i++)
            columnMap[header[i].Trim()] = i;

        var requiredColumns = new[] { "Date", "UserId", "Client_Type", "Chat_Conversations",
            "Credits_Used", "Overage_Cap", "Overage_Credits_Used", "Overage_Enabled",
            "ProfileId", "Subscription_Tier", "Total_Messages" };

        foreach (var col in requiredColumns)
        {
            if (!columnMap.ContainsKey(col))
            {
                _logger.LogWarning("Skipping file missing column '{Column}': {FileKey}", col, fileKey);
                return records;
            }
        }

        for (int i = 1; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (string.IsNullOrEmpty(line)) continue;

            try
            {
                var fields = ParseCsvLine(line);
                if (fields.Length < columnMap.Count) continue;

                var record = new UsageRecord(
                    Date: DateOnly.Parse(GetField(fields, columnMap, "Date"), CultureInfo.InvariantCulture),
                    UserId: GetField(fields, columnMap, "UserId"),
                    ClientType: GetField(fields, columnMap, "Client_Type"),
                    ChatConversations: int.Parse(GetField(fields, columnMap, "Chat_Conversations"), CultureInfo.InvariantCulture),
                    CreditsUsed: double.Parse(GetField(fields, columnMap, "Credits_Used"), CultureInfo.InvariantCulture),
                    OverageCap: double.Parse(GetField(fields, columnMap, "Overage_Cap"), CultureInfo.InvariantCulture),
                    OverageCreditsUsed: double.Parse(GetField(fields, columnMap, "Overage_Credits_Used"), CultureInfo.InvariantCulture),
                    OverageEnabled: bool.Parse(GetField(fields, columnMap, "Overage_Enabled")),
                    ProfileId: GetField(fields, columnMap, "ProfileId"),
                    SubscriptionTier: GetField(fields, columnMap, "Subscription_Tier"),
                    TotalMessages: int.Parse(GetField(fields, columnMap, "Total_Messages"), CultureInfo.InvariantCulture));

                records.Add(record);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Skipping row {Row} in file: {FileKey}", i + 1, fileKey);
            }
        }

        return records;
    }

    private static string GetField(string[] fields, Dictionary<string, int> columnMap, string columnName)
    {
        return fields[columnMap[columnName]].Trim().Trim('"');
    }

    private static string[] ParseCsvLine(string line)
    {
        var fields = new List<string>();
        var current = "";
        var inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"') inQuotes = !inQuotes;
            else if (c == ',' && !inQuotes) { fields.Add(current); current = ""; }
            else current += c;
        }
        fields.Add(current);
        return fields.ToArray();
    }
}
