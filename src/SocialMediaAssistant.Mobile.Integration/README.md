# Mobile host integration

The shared Core library deliberately does not select a platform-specific storage path.
A .NET MAUI host supplies its sandbox directory through IAppDataDirectoryProvider.

Example adapter for a future MAUI Android/iOS host:

    using Microsoft.Maui.Storage;
    using SocialMediaAssistant.Core.Storage;

    public sealed class MauiDataDirectoryProvider : IAppDataDirectoryProvider
    {
        public string GetWritableDataDirectory() => FileSystem.AppDataDirectory;
    }

    // During application startup:
    var store = new JsonFileStore(new MauiDataDirectoryProvider());

Keep platform data inside FileSystem.AppDataDirectory; do not use the Windows
G:\SocialMediaAssistant\UserData location on mobile. The same JSON filenames and
Core storage implementation can then be used by both hosts.

## Current toolchain gate

The Windows machine currently has no MAUI templates/workloads installed. Android SDK
inspection found only command-line tools in the default SDK directory and no Java
executable on PATH. Do not attempt a mobile build until the MAUI Android workload,
Android platform/build-tools, and a supported JDK are installed and verified.
iOS compilation additionally requires a macOS build host.