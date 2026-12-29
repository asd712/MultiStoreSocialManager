using Microsoft.Maui.Storage;
using SocialMediaAssistant.Core.Storage;
namespace SocialMediaAssistant.Mobile;
public sealed class MobileDataDirectoryProvider : IAppDataDirectoryProvider
{
    public string GetWritableDataDirectory() => FileSystem.AppDataDirectory;
}