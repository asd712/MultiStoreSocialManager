# MultiStore Social Manager

A Persian-first desktop and Android workspace for managing multiple shop and social-channel operations. The current source tree retains the internal `SocialMediaAssistant` project names.

## Included applications

- **Core** (`SocialMediaAssistant.Core`): shared records and local JSON storage/repository services.
- **Windows desktop** (`SocialMediaAssistant.Desktop`): WPF management interface.
- **Android** (`SocialMediaAssistant.Mobile`): .NET MAUI client using the shared core library.
- **Smoke tests** (`SocialMediaAssistant.Core.SmokeTests`): executable checks for storage safety, validation, duplicate handling, and concurrent repository operations.

## Current capabilities

The checked-in source includes local records for channels, products, contacts, bot profiles, scheduled content, and warehouse movements. Contact creation includes an explicit consent confirmation. The apps store data locally; the Android client uses its private application data directory.

## Important limitations

This source snapshot is a local data-management application. Live Rubika API connectivity, cloud synchronization, push notifications, automated publishing, and remote bot execution are not implemented. Bot enable/disable flags and scheduled posts are local records only; they do not activate remote services or publish content.

## Build prerequisites

- .NET 10 SDK
- For Android: .NET MAUI Android workload, Android SDK platform/build-tools, and a supported JDK
- Windows desktop build requires Windows and the Windows Desktop targeting pack

Build the core and desktop projects:

```powershell
dotnet build .\MultiStoreSocialManager.sln
```

Run the storage smoke checks:

```powershell
dotnet run --project .\src\SocialMediaAssistant.Core.SmokeTests\SocialMediaAssistant.Core.SmokeTests.csproj
```

Build the Android app (after installing the MAUI Android workload and Android SDK):

```powershell
dotnet build .\src\SocialMediaAssistant.Mobile\SocialMediaAssistant.Mobile.csproj -c Release -f net10.0-android
```

## Data and privacy

Do not commit real shop, channel, customer, contact, authentication, or schedule data. Runtime data, logs, build outputs, local settings, and secrets are excluded by `.gitignore`.

## Project provenance

Prepared from the SHA-256-verified source snapshot `SocialMediaAssistant_Backups/FULL_20261221_200004` (created 2026-12-21). Backup archives, generated binaries, runtime `UserData`, and build-validation output were intentionally not copied into this repository.

## License

No license has been declared yet. All rights remain with their respective owners until a license is selected.