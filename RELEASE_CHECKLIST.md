# Release Checklist

## Build

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Expected EXE:

```text
bin\Release\net8.0-windows\win-x64\publish\Windows11GamingOptimizer.exe
```

## SHA256

```powershell
Get-FileHash .\bin\Release\net8.0-windows\win-x64\publish\Windows11GamingOptimizer.exe -Algorithm SHA256
```

Add the SHA256 to the GitHub release notes.

## Commit statement

Release notes must include:

```text
This EXE was built from commit <commit hash>
```

Use:

```powershell
git rev-parse HEAD
```

## VirusTotal

- Upload or check the final EXE on VirusTotal.
- Record the scan date and URL in release notes.
- If detections appear, investigate before publishing.

## Code signing

- Current status: unsigned EXE.
- If code signing is added later, record certificate subject, issuer, thumbprint, and signing timestamp.

## Manual test checklist

- Normal launch shows warning once.
- Elevated launch shows warning once.
- Standard user launch shows warning, UAC, then dashboard without duplicate warning.
- Cancelled UAC exits without modifications.
- Dashboard default checked items are conservative only.
- VBS / memory integrity is unchecked by default.
- Edge policy cleanup does not touch Cookies, login state, Preferences, or User Data.
- Edge Game Assist preview shows only exact `Microsoft.Edge.GameAssist` packages.
- Backup folder is created before registry changes.
- `state.json` records original value, kind, missing status, new value, and restore status.
- Restore Previous Settings restores latest backup.
- Temp cleanup rejects suspicious `--user-temp` paths.
- Temp cleanup shows exact full paths and preview counts before deletion.
- Windows Update normal mode shows selected days, exact local end date, mode, and read-back value.
- Windows Update policy mode warns about “Managed by your organization”.
- Clear Windows Update pause/policy settings removes values created by the tool.
- Autoruns signature verification failure path refuses launch.
- Autoruns valid signature path logs publisher and thumbprint.
- MSI Afterburner does not silently install.
- Log file is created under `%LOCALAPPDATA%\Windows11GamingOptimizer\logs\`.

## Windows version tested

Record before release:

```powershell
systeminfo | findstr /B /C:"OS Name" /C:"OS Version"
```

Example:

```text
Windows 11 version tested: <fill in>
```
