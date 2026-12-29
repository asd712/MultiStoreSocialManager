using System.Text.Json;
using SocialMediaAssistant.Core.Storage;

var root = Path.Combine(Path.GetTempPath(), "SocialMediaAssistant.Core.SmokeTests", Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
var passed = 0;
try
{
    var provider = new TestDirectoryProvider(root);
    var store = new JsonFileStore(provider);
    var empty = await store.ReadListAsync<Probe>("records.json");
    Check(empty.Count == 0, "Missing file returns an empty list");

    var expected = new List<Probe> { new() { Id = "A-01", Label = "first" }, new() { Id = "B-02", Label = "second" } };
    await store.WriteListAsync("records.json", expected);
    var actual = await store.ReadListAsync<Probe>("records.json");
    Check(actual.Count == 2 && actual[0].Id == "A-01" && actual[1].Label == "second", "Write/read round trip");

    var filePath = store.GetPath("records.json");
    await File.WriteAllTextAsync(filePath, "{broken-json");
    var rejected = false;
    try { await store.WriteListAsync("records.json", expected); }
    catch (JsonException) { rejected = true; }
    Check(rejected, "Malformed existing JSON blocks overwrite");
    Check(await File.ReadAllTextAsync(filePath) == "{broken-json", "Malformed original remains untouched");
    await File.WriteAllTextAsync(filePath, "{\"unexpected\":true}");
    var objectRejected = false;
    try { await store.WriteListAsync("records.json", expected); }
    catch (JsonException) { objectRejected = true; }
    Check(objectRejected, "Existing JSON object cannot be overwritten as a list");
    Check(await File.ReadAllTextAsync(filePath) == "{\"unexpected\":true}", "Existing JSON object remains untouched");

    await File.WriteAllTextAsync(filePath, "null");
    var nullRejected = false;
    try { await store.WriteListAsync("records.json", expected); }
    catch (InvalidDataException) { nullRejected = true; }
    Check(nullRejected, "Existing JSON null cannot be overwritten as a list");
    Check(await File.ReadAllTextAsync(filePath) == "null", "Existing JSON null remains untouched");

    var traversalRejected = false;
    try { _ = store.GetPath("..\\outside.json"); }
    catch (ArgumentException) { traversalRejected = true; }
    Check(traversalRejected, "Path traversal is rejected");

    var repository = new JsonListRepository<Probe, string>(store, "repository.json", item => item.Id, StringComparer.Ordinal);
    await repository.AddAsync(new Probe { Id = "R-01", Label = "before" });
    var duplicateRejected = false;
    try { await repository.AddAsync(new Probe { Id = "R-01", Label = "duplicate" }); }
    catch (InvalidOperationException) { duplicateRejected = true; }
    Check(duplicateRejected, "Repository rejects duplicate keys");
    Check(await repository.UpdateAsync(new Probe { Id = "R-01", Label = "after" }), "Repository updates existing item");
    var repositoryItems = await repository.GetAllAsync();
    Check(repositoryItems.Count == 1 && repositoryItems[0].Label == "after", "Repository reads updated item");
    Check(await repository.DeleteAsync("R-01"), "Repository deletes existing item");
    Check(!await repository.DeleteAsync("R-01"), "Repository reports missing item on second delete");
    Check(!await repository.UpdateAsync(new Probe { Id = "missing", Label = "none" }), "Repository reports missing item on update");
    await repository.ReplaceAllAsync(new List<Probe> { new() { Id = "X-1", Label = "one" }, new() { Id = "X-2", Label = "two" } });
    Check((await repository.GetAllAsync()).Count == 2, "Repository replaces complete collection");
    var duplicateCollectionRejected = false;
    try { await repository.ReplaceAllAsync(new List<Probe> { new() { Id = "D-1" }, new() { Id = "D-1" } }); }
    catch (InvalidOperationException) { duplicateCollectionRejected = true; }
    Check(duplicateCollectionRejected, "Repository rejects duplicate keys in replacement collection");
    Check((await repository.GetAllAsync()).Count == 2, "Rejected replacement leaves stored collection unchanged");

    var concurrentRepository = new JsonListRepository<Probe, string>(store, "concurrent.json", item => item.Id, StringComparer.Ordinal);
    var concurrentAdds = Enumerable.Range(1, 24)
        .Select(i => concurrentRepository.AddAsync(new Probe { Id = $"C-{i:D2}", Label = $"item-{i:D2}" }));
    await Task.WhenAll(concurrentAdds);
    var concurrentItems = await concurrentRepository.GetAllAsync();
    Check(concurrentItems.Count == 24 && concurrentItems.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() == 24,
        "Concurrent adds through one repository preserve every item");
    Console.WriteLine($"PASS: {passed} checks");
}
finally
{
    if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
}

void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"FAIL: {name}");
    passed++;
    Console.WriteLine($"PASS: {name}");
}

sealed class Probe
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
}

sealed class TestDirectoryProvider(string directory) : IAppDataDirectoryProvider
{
    public string GetWritableDataDirectory() => directory;
}