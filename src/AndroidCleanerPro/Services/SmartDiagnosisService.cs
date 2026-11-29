using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AndroidCleanerPro.Services;

public sealed record DiagnosticSnapshot(
    DateTimeOffset TakenUtc,
    string Model,
    string AndroidVersion,
    string Symptom,
    string InventoryStatus,
    string BatteryStatus,
    string StorageStatus,
    IReadOnlyList<string> InstalledPackages,
    IReadOnlyList<DiagnosticFinding> Findings);

public sealed record DiagnosticFinding(
    string Package, string Priority, int Score, string Evidence, string Explanation,
    string Confidence, string InstalledAt);

public sealed record DiagnosticComparison(
    int BeforeCount, int AfterCount,
    IReadOnlyList<string> RemovedPackages,
    IReadOnlyList<string> NewPackages,
    IReadOnlyList<string> NoLongerFlagged,
    IReadOnlyList<string> NewlyFlagged);

public static class DiagnosticSnapshotStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static string Root => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AndroidCleanerPro", "diagnostics");

    private static string GetPath(string serial)
    {
        Directory.CreateDirectory(Root);
        // Locally salted HMAC prevents putting a raw serial in a filename.
        var saltPath = Path.Combine(Root, "local-salt.bin");
        var salt = File.Exists(saltPath) ? File.ReadAllBytes(saltPath) : null;
        if (salt is null || salt.Length != 32)
        {
            salt = RandomNumberGenerator.GetBytes(32);
            File.WriteAllBytes(saltPath, salt);
        }
        var token = Convert.ToHexString(HMACSHA256.HashData(salt,
            Encoding.UTF8.GetBytes(serial)));
        return Path.Combine(Root, token + ".json");
    }

    public static DiagnosticSnapshot? LoadBefore(string serial)
    {
        var path = GetPath(serial);
        return File.Exists(path)
            ? JsonSerializer.Deserialize<DiagnosticSnapshot>(File.ReadAllText(path))
            : null;
    }

    public static void SaveBefore(string serial, DiagnosticSnapshot snapshot)
    {
        var path = GetPath(serial);
        var staging = path + ".tmp";
        try
        {
            File.WriteAllText(staging, JsonSerializer.Serialize(snapshot, JsonOptions));
            File.Move(staging, path, true);
        }
        finally { if (File.Exists(staging)) File.Delete(staging); }
    }

    public static DiagnosticComparison Compare(DiagnosticSnapshot before, DiagnosticSnapshot after)
    {
        var oldPackages = before.InstalledPackages.ToHashSet(StringComparer.Ordinal);
        var newPackages = after.InstalledPackages.ToHashSet(StringComparer.Ordinal);
        var flaggedBefore = before.Findings.Where(x => x.Score >= 3)
            .Select(x => x.Package).ToHashSet(StringComparer.Ordinal);
        var flaggedAfter = after.Findings.Where(x => x.Score >= 3)
            .Select(x => x.Package).ToHashSet(StringComparer.Ordinal);
        return new DiagnosticComparison(
            before.InstalledPackages.Count, after.InstalledPackages.Count,
            oldPackages.Except(newPackages).Order().ToArray(),
            newPackages.Except(oldPackages).Order().ToArray(),
            flaggedBefore.Except(flaggedAfter).Order().ToArray(),
            flaggedAfter.Except(flaggedBefore).Order().ToArray());
    }
}

public sealed class SmartDiagnosisService(AdbService adb)
{
    public async Task<DiagnosticSnapshot> ScanAsync(string serial, string symptom,
        IProgress<AdwareScanProgress>? progress, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var manufacturer = await TryGetAsync(() => adb.GetPropertyAsync(serial, "ro.product.manufacturer"));
        var model = await TryGetAsync(() => adb.GetPropertyAsync(serial, "ro.product.model"));
        var android = await TryGetAsync(() => adb.GetPropertyAsync(serial, "ro.build.version.release"));

        var inventory = await new InventoryService(adb).ScanAsync(serial);
        ct.ThrowIfCancellationRequested();
        var battery = await TryGetAsync(() => adb.ExecuteAsync(serial, "shell", "dumpsys", "battery"));
        var storage = await TryGetAsync(() => adb.ExecuteAsync(serial, "shell", "df", "-h", "/data"));
        var findings = await new AdwareService(adb).ScanAsync(serial, progress, ct);
        ct.ThrowIfCancellationRequested();

        // Never classify missing permissions or inaccessible commands as safe.
        return new DiagnosticSnapshot(
            DateTimeOffset.UtcNow, (manufacturer + " " + model).Trim(), android,
            symptom,
            inventory.DateStatus,
            ExtractBattery(battery),
            ExtractStorage(storage),
            inventory.Packages.Select(p => p.Name).Order().ToArray(),
            findings.Select(f => new DiagnosticFinding(f.Package, f.Priority, f.Score,
                f.Indicators, f.Explanation, f.EvidenceConfidence, f.InstalledLabel)).ToArray());
    }

    private static async Task<string> TryGetAsync(Func<Task<string>> command)
    {
        try { return await command(); }
        catch (Exception ex) { return "Unavailable: " + ex.Message; }
    }

    private static string ExtractBattery(string text)
    {
        if (text.StartsWith("Unavailable:", StringComparison.Ordinal)) return text;
        var level = System.Text.RegularExpressions.Regex.Match(text, @"(?m)^\s*level:\s*(\d+)");
        var temp = System.Text.RegularExpressions.Regex.Match(text, @"(?m)^\s*temperature:\s*(\d+)");
        var state = System.Text.RegularExpressions.Regex.Match(text, @"(?m)^\s*status:\s*(\d+)");
        var parts = new List<string>();
        if (level.Success) parts.Add("Charge " + level.Groups[1].Value + "%");
        if (temp.Success && int.TryParse(temp.Groups[1].Value, out var t))
            parts.Add("Temperature " + (t / 10.0).ToString("F1") + "°C");
        if (state.Success) parts.Add("Charging state code " + state.Groups[1].Value);
        return parts.Count == 0 ? "Not reported by Android" : string.Join(" · ", parts);
    }

    private static string ExtractStorage(string text)
    {
        if (text.StartsWith("Unavailable:", StringComparison.Ordinal)) return text;
        var rows = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return rows.Length >= 2 ? rows[1].Trim() : "Not reported by Android";
    }
}
