# Android Cleaner Pro — Windows Technician Edition

Native C# / .NET 10 WPF application for owner-authorized Android diagnostics and app inventory.

## Install on Windows
Download `AndroidCleanerPro-Setup.exe` from the [latest published Release](https://github.com/Brcak/Android-Cleaner-Pro/releases/latest). Run the normal Windows installer. It includes Google's official Android Platform Tools (ADB); no separate ADB PATH setup is necessary. The PC still may need the phone manufacturer's USB driver, and the phone must approve USB debugging.

The [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) is required. The installer does not yet install it automatically.

## Software updates
The app checks for newer published GitHub Releases on startup. You can also use **Check for Updates**. After you approve an update, the app downloads the official installer, verifies its published SHA-256 checksum, launches the visible installer, and closes the old app. The new installer replaces the existing version without uninstalling first.

**Important for older installs:** A prior updater could close the app while starting its installer silently. If that happens, manually install the latest version from GitHub Releases **once** to get the newer, safer updater. For diagnostics, see [Update Troubleshooting](docs/UPDATES.md); logs are written to `%LOCALAPPDATA%\AndroidCleanerPro\logs\updater.log`.

## Desktop menu, toolbar and settings
The main window now includes a conventional **File / Device / Tools / Help** menu and a quick-access toolbar for refreshing phones, phone information, adware diagnostics, Settings, update checks and About. **Tools → Settings** lets technicians choose whether to check for updates at launch and optionally use a custom ADB executable. Preferences are saved per Windows user in `%LOCALAPPDATA%\\AndroidCleanerPro\\settings.json`; the default continues to use bundled ADB. **Help → About** displays the installed version, .NET runtime, and project links. See [Settings and navigation](docs/SETTINGS_AND_MENUS.md).

## Features
- **Smart Diagnosis**: one-click guided app and device security/health triage, offline per-phone before/after baseline snapshots, prioritized review findings, and printable HTML diagnosis reports ([guide](docs/SMART_DIAGNOSIS.md)).
- Device discovery and connection status
- **Connection Recovery**: read-only troubleshooting for ADB unauthorized/offline/recovery/sideload and Fastboot, safe ADB-server restart, and Safe Mode guidance for malware-blocked phones ([guide](docs/CONNECTION_RECOVERY.md)). Does not force authorization or bypass debugging security.
- Phone manufacturer/model, Android version, battery and storage data (when available over ADB)
- App inventory with system/user, Google, Samsung, Motorola, T-Mobile, Banking/Finance and familiar-vendor categories, plus package search and installation-age filters (1/2/7/30 days) ([guide](docs/APP_INVENTORY_FILTERS.md)). Category labels are not verification or malware verdicts.
- **Security Scanner 2.0**: correlates Android-enabled accessibility services and notification listeners, overlay AppOps, declared permissions, and install timestamps; includes recent-install / review-priority / search filters. Findings require technician interpretation ([guide](docs/SECURITY_SCANNER_2.md)).
- **Android Log Viewer**: read-only 500-line Logcat snapshots with error/warning and text filters; optional privacy-aware export.
- **Repair Job Records**: local SQLite ticket history with before/after diagnosis notes and printable HTML customer reports (browser Print → Save as PDF).
- **Hazard App Database**: a private local SQLite log of technician hazard/review markings and success/failure records for app removals performed in the tool, with JSON export ([guide](docs/HAZARD_DATABASE.md)).
- Single-package uninstall with explicit technician confirmation
- Recovery reboot with confirmation; manual Safe Mode guidance
- **Firmware / Fastboot Tools**: detect Fastboot devices, inspect bootloader state and verify firmware image checksums; limited, manually confirmed single-partition flashing only for already-unlocked compatible devices ([guide](docs/FIRMWARE_FLASHING.md)). Samsung Odin/Download Mode flashing is not implemented.
- **FRP Recovery Assistant**: owner-verification checklist and official Google/Samsung/Motorola/Pixel account-recovery instructions; works without ADB, never bypasses FRP ([guide](docs/FRP_RECOVERY.md)).
- JSON reports

The application has a custom mascot icon; installed Android app icons in the inventory are not yet implemented. Adware indicators and foreground observations are not proof of malware or proof of which app generated an advertisement. The tool is experimental, not an antivirus product. Package-name flags do not establish malware, and uninstalling can erase app data. Use only with the device owner's permission. Some reports and logcat snapshots may contain customer data. Review before sharing.

## Developers
Install the .NET 10 SDK on Windows and run `./build-dotnet-windows.ps1`. CI builds and Inno Setup releases use [Windows .NET Build](https://github.com/Brcak/Android-Cleaner-Pro/actions/workflows/windows-dotnet.yml).

The older Python prototype is available through Git history.
