namespace SocialMediaAssistant.Core.Storage;

/// <summary>
/// Small platform-neutral repository for JSON-backed lists.
/// A repository instance serializes its own read/modify/write operations.
/// </summary>
public sealed class JsonListRepository<T, TKey> where TKey : notnull
{
    private readonly JsonFileStore _store;
    private readonly string _fileName;
    private readonly Func<T, TKey> _keySelector;
    private readonly IEqualityComparer<TKey> _comparer;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public JsonListRepository(
        JsonFileStore store,
        string fileName,
        Func<T, TKey> keySelector,
        IEqualityComparer<TKey>? comparer = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        _fileName = fileName;
        _keySelector = keySelector ?? throw new ArgumentNullException(nameof(keySelector));
        _comparer = comparer ?? EqualityComparer<TKey>.Default;
    }

    public async Task<IReadOnlyList<T>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await _store.ReadListAsync<T>(_fileName, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ReplaceAllAsync(IReadOnlyCollection<T> items, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var keys = new HashSet<TKey>(_comparer);
            foreach (var item in items)
            {
                ArgumentNullException.ThrowIfNull(item);
                if (!keys.Add(_keySelector(item)))
                    throw new InvalidOperationException("The collection contains duplicate keys.");
            }
            await _store.WriteListAsync(_fileName, items, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }
    public async Task AddAsync(T item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var items = await _store.ReadListAsync<T>(_fileName, cancellationToken);
            var key = _keySelector(item);
            if (items.Any(existing => _comparer.Equals(_keySelector(existing), key)))
                throw new InvalidOperationException("An item with the same key already exists.");
            items.Add(item);
            await _store.WriteListAsync(_fileName, items, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> UpdateAsync(T item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var items = await _store.ReadListAsync<T>(_fileName, cancellationToken);
            var key = _keySelector(item);
            var index = items.FindIndex(existing => _comparer.Equals(_keySelector(existing), key));
            if (index < 0)
                return false;
            items[index] = item;
            await _store.WriteListAsync(_fileName, items, cancellationToken);
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeleteAsync(TKey key, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var items = await _store.ReadListAsync<T>(_fileName, cancellationToken);
            var index = items.FindIndex(existing => _comparer.Equals(_keySelector(existing), key));
            if (index < 0)
                return false;
            items.RemoveAt(index);
            await _store.WriteListAsync(_fileName, items, cancellationToken);
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }
}