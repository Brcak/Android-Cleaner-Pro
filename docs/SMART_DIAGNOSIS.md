# Smart Diagnosis — guided Android troubleshooting

**Open:** Home → **Start Smart Diagnosis** or Tools → Smart Diagnosis.

## Typical workflow

1. Connect a phone whose owner has already approved USB debugging, then click **Find Phone**.
2. Open **Start Smart Diagnosis**. Choose the reported symptom (pop-up ads, overheating/battery drain, freezing, unknown apps, notification/permission concerns, or general check).
3. Click **Run Full Diagnosis**. The scanner reads available Android properties, installed-app inventory and installation dates, battery and storage summaries, plus Security Scanner 2.0 findings. Operations are read-only. The app displays what was unavailable rather than interpreting it as safe.
4. Review elevated findings and use **Review in Hazard Database** to document technician evidence; nothing is automatically removed.
5. To establish a baseline, click **Save Before Snapshot** and approve local storage. After performing an owner-approved repair, run another diagnosis and click **Compare After Repair**.
6. Export a printable HTML report and use your web browser's Print → Save as PDF. Review package names and diagnostics for private information before sharing.

### Comparison semantics

A before/after comparison lists packages missing and newly installed, and packages newly or no longer flagged at score 3 or above. **Missing** does not conclusively prove uninstallation (packages can be hidden or disabled); **no longer flagged** does not prove the device is clean. The comparison is for the same local PC and selected phone. Only one saved **before** baseline is retained per phone, and saving another replaces the earlier one.

Snapshots are stored offline under `%LOCALAPPDATA%\AndroidCleanerPro\diagnostics\`. Their filenames are derived from a locally salted HMAC of the Android serial rather than containing the plain serial. Snapshot JSON **does contain installed package names and diagnostic evidence**; it is not encrypted and should be treated as customer data. No automatic cloud upload or telemetry is added.

### Capabilities and limitations

- Reads Android's reported app install timestamps where accessible. A recovered or migrated phone may report different first-install dates.
- Checks enabled accessibility / notification services and overlay AppOps as exposed by Android. A permission or enabled service is not malware proof.
- Reads battery level and temperature when available; this **is not** a real battery wear/health estimate.
- Reads filesystem usage from `df -h /data` when permitted.
- Does not bypass ADB authorization, root the phone, erase content, auto-uninstall apps, verify vendor signing certificates, download cloud reputation data, or change device security.
- Device support and log/permission availability vary by Android release and OEM.
- The scanner calls the existing inventory and security scan modules, so large app lists may take time. Cancellation is not yet exposed in this guided window; users should not disconnect a phone while active operations are running.

### Quick validation checklist

1. Connect an authorized Android test phone and run a diagnosis.
2. Confirm the summary includes model, Android, inventory, battery and storage status, or states unavailable.
3. Save a before baseline, close and reopen the window, and confirm it still offers a comparison.
4. Re-scan after an intentionally installed or uninstalled benign test app and confirm that app appears in the comparison.
5. Export HTML and open it in a browser; ensure package names are escaped.
6. Confirm no apps have been removed unless a technician explicitly used a separate uninstall action.

See also [Security Scanner 2.0](SECURITY_SCANNER_2.md), [Hazard Database](HAZARD_DATABASE.md), and [Simple UI](SIMPLE_UI.md).
