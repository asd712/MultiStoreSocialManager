namespace SocialMediaAssistant.Core.Storage;

/// <summary>Supplies a writable application-data directory for the current host platform.</summary>
public interface IAppDataDirectoryProvider
{
    string GetWritableDataDirectory();
}