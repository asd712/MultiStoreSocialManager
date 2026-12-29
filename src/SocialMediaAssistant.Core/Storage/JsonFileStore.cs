using System.Text.Json;

namespace SocialMediaAssistant.Core.Storage;

/// <summary>
/// Platform-neutral JSON storage. The host application supplies its writable data directory.
/// Existing malformed files are never silently replaced.
/// </summary>
public sealed class JsonFileStore
{
    private readonly string _directory;
    private readonly JsonSerializerOptions _options;

    public JsonFileStore(IAppDataDirectoryProvider directoryProvider, JsonSerializerOptions? options = null)
        : this(directoryProvider?.GetWritableDataDirectory() ?? throw new ArgumentNullException(nameof(directoryProvider)), options)
    {
    }

    public JsonFileStore(string writableDataDirectory, JsonSerializerOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(writableDataDirectory);
        _directory = Path.GetFullPath(writableDataDirectory);
        _options = options ?? new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };
    }

    public string GetPath(string fileName)
    {
        ValidateFileName(fileName);
        return Path.Combine(_directory, fileName);
    }

    public async Task<List<T>> ReadListAsync<T>(string fileName, CancellationToken cancellationToken = default)
    {
        var path = GetPath(fileName);
        if (!File.Exists(path))
            return [];

        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            32768, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var result = await JsonSerializer.DeserializeAsync<List<T>>(stream, _options, cancellationToken);
        return result ?? throw new InvalidDataException($"The JSON list in '{fileName}' is null.");
    }

    public async Task WriteListAsync<T>(string fileName, IReadOnlyCollection<T> items,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        var path = GetPath(fileName);
        Directory.CreateDirectory(_directory);

        if (File.Exists(path))
        {
            await using var check = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
                32768, FileOptions.Asynchronous | FileOptions.SequentialScan);
            _ = await JsonSerializer.DeserializeAsync<List<JsonElement>>(check, _options, cancellationToken)
                ?? throw new InvalidDataException($"The JSON list in '{fileName}' is null.");
        }

        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                32768, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, items, _options, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            await using (var verify = new FileStream(temp, FileMode.Open, FileAccess.Read, FileShare.Read,
                32768, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                _ = await JsonSerializer.DeserializeAsync<List<JsonElement>>(verify, _options, cancellationToken)
                    ?? throw new InvalidDataException($"The JSON list in '{fileName}' is null.");
            }

            if (File.Exists(path))
                File.Replace(temp, path, null, ignoreMetadataErrors: true);
            else
                File.Move(temp, path);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }

    private static void ValidateFileName(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        if (!string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal) ||
            fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("Only a plain file name is allowed.", nameof(fileName));
    }
}