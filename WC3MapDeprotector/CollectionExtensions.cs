namespace WC3MapDeprotector;

public static class CollectionExtensions
{
    public static void AddRange<T>(this HashSet<T> hashSet, IEnumerable<T> items)
    {
        if (hashSet == null || items == null) return;
        hashSet.UnionWith(items);
    }

    public static void AddRange<TKey, TValue>(this Dictionary<TKey, TValue> dictionary, IEnumerable<KeyValuePair<TKey, TValue>> items)
    {
        if (dictionary == null || items == null) return;
        foreach (var kvp in items)
        {
            dictionary.TryAdd(kvp.Key, kvp.Value);
        }
    }
}