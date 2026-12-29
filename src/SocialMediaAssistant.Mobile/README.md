# SocialMediaAssistant Android

.NET MAUI Android client for `SocialMediaAssistant.Core`.

## Features

- Home dashboard with local record counts
- Channel registry
- Product catalog and stock details
- Contact registry with an explicit consent confirmation
- Local bot profiles and enable/disable flags
- Content scheduling records
- Warehouse movement records

## Data and privacy

The app stores its JSON data under Android's private `FileSystem.AppDataDirectory`. It does not read or write the Windows desktop application's data directory. Contact records require the operator to confirm that consent has been obtained before saving. Store only information necessary for the intended workflow.

## Current limitations

This build is a local data-management client. Live Rubika API connectivity, cloud synchronization, push notifications, and automated publishing are not implemented. Bot switches and scheduled items are local records only; they do not activate remote bots or publish content.

## Build prerequisites

- .NET 10 SDK
- .NET MAUI Android workload
- Android SDK platform and build-tools
- JDK supported by the installed Android tooling (Android Studio's bundled JDK is preferred)

Build from this directory:

```powershell
dotnet workload list
dotnet build .\SocialMediaAssistant.Mobile.csproj -c Release -f net10.0-android
```

iOS compilation requires a macOS build host.
