using System;
using System.IO;
using SocialMediaAssistant.Core.Storage;

namespace SocialMediaAssistant.Desktop;

public sealed class WindowsDataDirectoryProvider : IAppDataDirectoryProvider
{
    public static WindowsDataDirectoryProvider Instance { get; } = new();
    public static string DataDirectory => Instance.GetWritableDataDirectory();

    private WindowsDataDirectoryProvider() { }

    public string GetWritableDataDirectory()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var existingData = Path.Combine(current.FullName, "UserData");
            if (Directory.Exists(existingData))
                return existingData;
            current = current.Parent;
        }

        var localData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SocialMediaAssistant",
            "UserData");
        Directory.CreateDirectory(localData);
        return localData;
    }

    public static JsonFileStore CreateStore() => new(Instance);
}
