using System.Collections;

namespace TUtility.Collections;

/// <summary>按加入顺序保存元素，各次操作加锁，枚举使用独立快照。</summary>
/// <typeparam name="T">元素类型。</typeparam>
public sealed class SynchronizedList<T> : IList<T>, IReadOnlyList<T>
{
    /// <summary>保护列表的单次读写及快照创建。</summary>
    private readonly object _syncRoot = new();

    /// <summary>在锁内访问的有序元素存储。</summary>
    private readonly List<T> _items = new();

    /// <summary>获取或替换指定位置的元素。</summary>
    public T this[int index]
    {
        get { lock (_syncRoot) return _items[index]; }
        set { lock (_syncRoot) _items[index] = value; }
    }

    /// <summary>获取当前元素数量。</summary>
    public int Count { get { lock (_syncRoot) return _items.Count; } }

    /// <summary>允许增加、删除和替换元素。</summary>
    public bool IsReadOnly => false;

    /// <summary>将元素追加到列表末尾。</summary>
    public void Add(T item) { lock (_syncRoot) _items.Add(item); }

    /// <summary>移除列表中的所有元素。</summary>
    public void Clear() { lock (_syncRoot) _items.Clear(); }

    /// <summary>判断当前列表是否包含指定元素。</summary>
    public bool Contains(T item) { lock (_syncRoot) return _items.Contains(item); }

    /// <summary>将当前有序元素复制到目标数组。</summary>
    public void CopyTo(T[] array, int arrayIndex) { lock (_syncRoot) _items.CopyTo(array, arrayIndex); }

    /// <summary>获取指定元素第一次出现的位置。</summary>
    public int IndexOf(T item) { lock (_syncRoot) return _items.IndexOf(item); }

    /// <summary>在指定位置插入元素。</summary>
    public void Insert(int index, T item) { lock (_syncRoot) _items.Insert(index, item); }

    /// <summary>移除指定元素第一次出现的位置。</summary>
    public bool Remove(T item) { lock (_syncRoot) return _items.Remove(item); }

    /// <summary>移除指定位置的元素。</summary>
    public void RemoveAt(int index) { lock (_syncRoot) _items.RemoveAt(index); }

    /// <summary>复制当前内容，后续写入不影响已创建的枚举器。</summary>
    public IEnumerator<T> GetEnumerator()
    {
        lock (_syncRoot) return ((IEnumerable<T>)_items.ToArray()).GetEnumerator();
    }

    /// <summary>通过非泛型接口枚举同一份有序快照。</summary>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
