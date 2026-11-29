using System.ComponentModel;
using System.IO;
using System.Net;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using AndroidCleanerPro.Services;
using Microsoft.Win32;

namespace AndroidCleanerPro;

public partial class SmartDiagnosisWindow : Window
{
    private readonly AdbService _adb;
    private readonly string _serial;
    private DiagnosticSnapshot? _current;
    private DiagnosticSnapshot? _before;
    private DiagnosticComparison? _comparison;
    private bool _busy;

    public SmartDiagnosisWindow(AdbService adb, DeviceInfo device)
    {
        InitializeComponent();
        _adb = adb;
        _serial = device.Serial;
        DeviceLabel.Text = $"Device: {device.Serial} (authorized)";
        TryLoadBefore();
        UpdateGuidance();
    }

    private void TryLoadBefore()
    {
        try
        {
            _before = DiagnosticSnapshotStore.LoadBefore(_serial);
            if (_before is not null)
                StatusText.Text = $"Previous baseline from {_before.TakenUtc.ToLocalTime():g} found. Run a fresh diagnosis to compare.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Saved baseline unavailable: " + ex.Message;
        }
    }

    private string Symptom => (SymptomBox.SelectedItem as ComboBoxItem)?.Content?.ToString()
        ?? "General device health check";

    private void Symptom_Changed(object sender, SelectionChangedEventArgs e) => UpdateGuidance();

    private void UpdateGuidance()
    {
        if (GuidanceText is null) return;
        GuidanceText.Text = Symptom switch
        {
            "Pop-up ads and unwanted redirects" =>
                "Focus on overlays, accessibility, recent installs, and foreground activity. A focused app is not necessarily the ad provider.",
            "Phone overheats or battery drains quickly" =>
                "Check battery temperature and charge status, then review recently installed apps. This scan cannot measure actual battery wear or prove a thermal cause.",
            "Phone freezes or crashes" =>
                "Look for recently updated apps and check Android Log Viewer (Advanced Tools) for crashes. This scan cannot diagnose all hardware faults.",
            "Unknown apps appeared" =>
                "Review installation dates and package IDs; app identity cannot be verified from a familiar-looking name.",
            "Strange notifications or permissions" =>
                "Inspect enabled notification listeners, accessibility services and overlay access, then review each app with the owner.",
            _ => "Review supported security signals, battery and storage data, and areas Android did not expose."
        };
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        ScanButton.IsEnabled = !busy;
        SaveBeforeButton.IsEnabled = !busy && _current is not null;
        CompareButton.IsEnabled = !busy && _current is not null && _before is not null;
        ExportButton.IsEnabled = !busy && _current is not null;
        ReviewButton.IsEnabled = !busy && FindingsGrid.SelectedItem is DiagnosticFinding;
    }

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        SetBusy(true);
        _current = null;
        _comparison = null;
        FindingsGrid.ItemsSource = null;
        ScanProgress.Value = 0;
        StatusText.Text = "Reading authorized Android device data. No apps will be removed.";
        try
        {
            var progress = new Progress<AdwareScanProgress>(p =>
            {
                ScanProgress.Value = p.Total == 0 ? 100 : 100.0 * p.Finished / p.Total;
                StatusText.Text = $"Reviewing app {p.Finished} of {p.Total}...";
            });
            _current = await new SmartDiagnosisService(_adb).ScanAsync(
                _serial, Symptom, progress, CancellationToken.None);
            ScanProgress.Value = 100;
            FindingsGrid.ItemsSource = _current.Findings
                .Where(f => f.Score >= 2 || f.Priority == "Incomplete")
                .OrderByDescending(f => f.Score)
                .ThenBy(f => f.Package)
                .ToArray();
            var elevated = _current.Findings.Count(f => f.Priority == "Elevated review");
            var review = _current.Findings.Count(f => f.Priority == "Review");
            var incomplete = _current.Findings.Count(f => f.Priority == "Incomplete");
            SummaryText.Text =
                $"{_current.Model} · Android {_current.AndroidVersion}\n" +
                $"Installed packages: {_current.InstalledPackages.Count} · Elevated review: {elevated} · Review: {review} · Incomplete: {incomplete}\n" +
                $"Battery: {_current.BatteryStatus}\nStorage: {_current.StorageStatus}\n" +
                $"Install-date evidence: {_current.InventoryStatus}\n" +
                "The findings are clues, not a clean bill of health or proof of malware.";
            StatusText.Text = "Diagnosis completed. Review the findings, then save a baseline before making any changes.";
            ComparisonText.Text = _before is null
                ? "No saved baseline for this phone. Save Before Snapshot to compare later."
                : $"Earlier snapshot available ({_before.TakenUtc.ToLocalTime():g}). Select Compare After Repair.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Diagnosis could not finish: " + ex.Message;
            SummaryText.Text = "No completed diagnosis available. Check Connection Help and try again.";
        }
        finally { SetBusy(false); }
    }

    private void SaveBefore_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _current is null) return;
        if (MessageBox.Show(this,
                "Save this phone's installed package list and scanner evidence locally as the BEFORE baseline? " +
                "A later baseline for the same phone will replace the older baseline. No data is uploaded.",
                "Save baseline", MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            DiagnosticSnapshotStore.SaveBefore(_serial, _current);
            _before = _current;
            _comparison = null;
            ComparisonText.Text = $"Baseline saved {_before.TakenUtc.ToLocalTime():g}. Complete the authorized repair, then run diagnosis again and compare.";
            StatusText.Text = "Before snapshot saved on this computer.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Could not save baseline: " + ex.Message;
        }
        SetBusy(false);
    }

    private void Compare_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _before is null || _current is null) return;
        if (_current.TakenUtc <= _before.TakenUtc)
        {
            StatusText.Text = "Run a new diagnosis after saving the baseline before comparing.";
            return;
        }
        _comparison = DiagnosticSnapshotStore.Compare(_before, _current);
        static string Preview(IReadOnlyList<string> entries) =>
            entries.Count == 0 ? "none" : string.Join(", ", entries.Take(10)) +
            (entries.Count > 10 ? $" (+{entries.Count - 10} more)" : "");
        ComparisonText.Text =
            $"Before/after: {_comparison.BeforeCount} → {_comparison.AfterCount} packages\n" +
            $"Removed/missing: {Preview(_comparison.RemovedPackages)}\n" +
            $"Newly present: {Preview(_comparison.NewPackages)}\n" +
            $"No longer flagged: {Preview(_comparison.NoLongerFlagged)}\n" +
            $"Newly flagged: {Preview(_comparison.NewlyFlagged)}";
        StatusText.Text =
            "Comparison complete. Missing or no-longer-flagged apps are not proof of repair; investigate remaining symptoms.";
    }

    private void Findings_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var item = FindingsGrid.SelectedItem as DiagnosticFinding;
        SelectedPackage.Text = item?.Package ?? "Select an app";
        SelectedReason.Text = item?.Explanation ?? "No finding selected.";
        SelectedConfidence.Text = item?.Confidence ?? "—";
        SelectedInstalled.Text = item?.InstalledAt ?? "—";
        if (ReviewButton is not null) ReviewButton.IsEnabled = !_busy && item is not null;
    }

    private void Review_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || FindingsGrid.SelectedItem is not DiagnosticFinding item) return;
        new HazardDatabaseWindow(item.Package,
            $"{item.Priority}: {item.Evidence}. {item.Explanation}") { Owner = this }.ShowDialog();
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _current is null) return;
        var dialog = new SaveFileDialog
        {
            Filter = "Printable HTML (*.html)|*.html",
            FileName = "android-smart-diagnosis.html"
        };
        if (dialog.ShowDialog(this) != true) return;
        static string E(string value) => WebUtility.HtmlEncode(value);
        static string Multiline(string value) => E(value).Replace("\r\n", "\n").Replace("\n", "<br>");
        var current = _current;
        var html = new StringBuilder("""
            <!doctype html><html lang="en"><head><meta charset="utf-8">
            <title>Smart Diagnosis Report</title><style>
            body{font:14px Segoe UI,Arial,sans-serif;max-width:920px;margin:42px auto;color:#1b2937}
            h1{border-bottom:3px solid #0f766e;padding-bottom:15px}
            table{border-collapse:collapse;width:100%;font-size:12px}
            td,th{border:1px solid #ccd8e0;padding:8px;vertical-align:top;word-break:break-word}
            th{background:#ebf2f6;text-align:left}section{margin:18px 0;line-height:1.5}
            .notice{background:#f6f7e9;padding:12px;border-left:4px solid #a87916}
            @media print{body{margin:12mm}}</style></head><body>
            <h1>Android Cleaner Pro · Smart Diagnosis</h1>
            """);
        html.Append("<section><b>Checked:</b> ").Append(E(current.TakenUtc.ToLocalTime().ToString("g")))
            .Append("<br><b>Device:</b> ").Append(E(current.Model))
            .Append("<br><b>Android:</b> ").Append(E(current.AndroidVersion))
            .Append("<br><b>Reported symptom:</b> ").Append(E(current.Symptom))
            .Append("<br><b>Packages found:</b> ").Append(current.InstalledPackages.Count)
            .Append("<br><b>Battery:</b> ").Append(E(current.BatteryStatus))
            .Append("<br><b>Storage:</b> ").Append(E(current.StorageStatus))
            .Append("<br><b>Installation timestamps:</b> ").Append(E(current.InventoryStatus))
            .Append("</section><div class=\"notice\">These are diagnostic clues, not a verified malware classification. " +
                    "Missing or inaccessible data is not proof of safety. No automatic removals occurred.</div>");
        html.Append("<h2>Findings requiring review</h2><table><tr><th>Package</th><th>Priority</th><th>Evidence</th><th>Explanation</th></tr>");
        foreach (var item in current.Findings.Where(x => x.Score >= 2 || x.Priority == "Incomplete"))
            html.Append("<tr><td>").Append(E(item.Package)).Append("</td><td>")
                .Append(E(item.Priority)).Append("</td><td>")
                .Append(E(item.Evidence)).Append("</td><td>")
                .Append(E(item.Explanation)).Append("</td></tr>");
        html.Append("</table>");
        if (_comparison is not null)
        {
            html.Append("<h2>Before &amp; after comparison</h2><section>")
                .Append($"Before packages: {_comparison.BeforeCount}; After packages: {_comparison.AfterCount}<br>")
                .Append("<b>Missing:</b> ").Append(E(string.Join(", ", _comparison.RemovedPackages)))
                .Append("<br><b>New:</b> ").Append(E(string.Join(", ", _comparison.NewPackages)))
                .Append("<br><b>No longer flagged:</b> ").Append(E(string.Join(", ", _comparison.NoLongerFlagged)))
                .Append("<br><b>Newly flagged:</b> ").Append(E(string.Join(", ", _comparison.NewlyFlagged)))
                .Append("</section>");
        }
        html.Append("<p>Review for customer-sensitive data before sharing. Print to PDF using your web browser.</p></body></html>");
        try
        {
            await File.WriteAllTextAsync(dialog.FileName, html.ToString(), Encoding.UTF8);
            StatusText.Text = "Report saved locally. Open the HTML file in a browser and Print to PDF.";
        }
        catch (Exception ex) { StatusText.Text = "Report export failed: " + ex.Message; }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
