# MultiStore Social Manager

[![.NET build and smoke tests](https://github.com/asd712/MultiStoreSocialManager/actions/workflows/dotnet.yml/badge.svg)](https://github.com/asd712/MultiStoreSocialManager/actions/workflows/dotnet.yml)

A Persian-first management workspace for shops and social-channel sales operations. MultiStore Social Manager brings product, inventory, customer, channel, content-planning, and bot-profile records into one desktop and mobile-oriented solution, with a shared .NET core and local-first data storage.

## Product overview

The project is designed around the day-to-day workflow of small shops and multi-store operators: organize products and stock, keep customer and channel records, prepare content schedules, and manage operational information from a single application family.

## Applications and components

- **Windows desktop — WPF:** the primary desktop management application, with dedicated screens for products, channels, contacts, bot profiles, schedules, and warehouse movements.
- **Android client — .NET MAUI:** a mobile companion with a dashboard and corresponding local-management screens.
- **Shared Core — .NET 10:** reusable domain records, JSON storage, and repository services used by the platform clients.
- **Smoke tests:** executable validation for storage integrity, input/path safety, duplicate handling, update/delete operations, and concurrent repository access.

## Key capabilities

- Product catalog and stock information.
- Shop and social-channel records.
- Customer/contact management with an explicit consent confirmation before saving.
- Local bot-profile management and configuration flags.
- Content scheduling records for planning social posts.
- Warehouse movement records.
- Local JSON persistence with safeguards against malformed data, path traversal, and duplicate records.
- Platform-specific application data directories, keeping each app's local data within its own environment.
- Persian-first interface direction for practical shop-management workflows.

## Technology

- C# and .NET 10
- WPF for Windows desktop
- .NET MAUI for Android
- Shared class library and repository abstractions
- JSON-based local persistence
- GitHub Actions for continuous build and smoke-test validation

## Architecture

```text
MultiStoreSocialManager.sln
└── src/
    ├── SocialMediaAssistant.Core/             Shared models and storage
    ├── SocialMediaAssistant.Core.SmokeTests/  Automated storage checks
    ├── SocialMediaAssistant.Desktop/          Windows WPF application
    └── SocialMediaAssistant.Mobile/           .NET MAUI Android client
```

## Build and run

### Windows desktop and shared Core

Requirements: Windows and the .NET 10 SDK.

```powershell
dotnet build .\MultiStoreSocialManager.sln --configuration Release
dotnet run --project .\src\SocialMediaAssistant.Desktop\SocialMediaAssistant.Desktop.csproj --configuration Release
```

### Smoke tests

```powershell
dotnet run --project .\src\SocialMediaAssistant.Core.SmokeTests\SocialMediaAssistant.Core.SmokeTests.csproj --configuration Release
```

### Android client

Requirements: .NET 10 SDK, .NET MAUI Android workload, Android SDK platform/build-tools, and a supported JDK.

```powershell
dotnet workload install maui-android
dotnet build .\src\SocialMediaAssistant.Mobile\SocialMediaAssistant.Mobile.csproj --configuration Release --framework net10.0-android
```

## Validation

The current source snapshot has been validated locally:

- **Solution build:** successful.
- **Build warnings/errors:** 0 warnings and 0 errors.
- **Core smoke tests:** all 19 checks passed.
- **Continuous integration:** GitHub Actions builds the Windows desktop/Core solution and runs the Core smoke checks on pushes and pull requests.

The Android MAUI client is included as a separate platform target and requires the Android toolchain described above.

## Integration scope

This version provides local-first management workflows. Rubika account connectivity, cloud synchronization, push notifications, automatic publishing, and remote bot execution are future integration work; local bot settings and scheduled items organize information but do not trigger remote actions. This separation keeps the current application useful for organizing shop operations without implying that external services are already connected.

## Data and privacy

Application records are stored locally in platform-specific application data directories. Do not commit real shop, channel, customer, contact, authentication, or schedule data. Runtime data, logs, build outputs, local settings, and secrets are excluded from version control.

## Project provenance

Prepared from the SHA-256-verified source snapshot `SocialMediaAssistant_Backups/FULL_20261221_200004` (created 2026-12-21). Backup archives, generated binaries, runtime user data, and build-validation logs are not part of the repository.

## License

No open-source license has been selected. All rights remain with their respective owners; public visibility does not grant permission to reuse or redistribute the source.