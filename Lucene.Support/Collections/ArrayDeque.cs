using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Lucene.Support;

/// <summary>
/// Java's ArrayDeque: a ring that takes and gives elements at both ends. It forgets what leaves it, takes no memory before the first element,
/// and a foreach over it makes no object
/// </summary>
public sealed class ArrayDeque<T> : ICollection<T>, IReadOnlyCollection<T>
{
    private const int FirstLength = 8;

    private Slot[] ring;
    private int head; // the slot of the first element, 0 while there are no slots
    private int count;

    public ArrayDeque()
    {
        ring = [];
    }

    /// <param name="capacity">the number of elements it takes without growing</param>
    public ArrayDeque(int capacity)
    {
        ring = capacity > 0 ? new Slot[capacity] : [];
    }

    public int Count => count;

    public bool IsEmpty => count == 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AddLast(T item)
    {
        if (item is null)
            ThrowNull();
        if (count == ring.Length)
            Grow();
        At(count) = item;
        count++;
    }

    public void Add(T item) => AddLast(item);

    public void Push(T item)
    {
        if (item is null)
            ThrowNull();
        if (count == ring.Length)
            Grow();
        head = (head == 0 ? ring.Length : head) - 1;
        ring[head].Value = item;
        count++;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public T RemoveFirst()
    {
        if (count == 0)
            ThrowEmpty();
        T item = Take(ref ring[head].Value);
        if (++head == ring.Length)
            head = 0;
        count--;
        return item;
    }

    public T Remove() => RemoveFirst();

    public T Pop() => RemoveFirst();

    public T RemoveLast()
    {
        if (count == 0)
            ThrowEmpty();
        return Take(ref At(--count));
    }

    /// <summary>The first element, which leaves, or null (0 for a number) if there is none</summary>
    public T? PollFirst() => count == 0 ? default : RemoveFirst();

    /// <summary>The first element, which stays, or null (0 for a number) if there is none</summary>
    public T? Peek() => count == 0 ? default : ring[head].Value;

    public T First
    {
        get
        {
            if (count == 0)
                ThrowEmpty();
            return ring[head].Value;
        }
    }

    public T Last
    {
        get
        {
            if (count == 0)
                ThrowEmpty();
            return At(count - 1);
        }
    }

    public bool Contains(T item) => IndexOf(item) >= 0;

    public bool Remove(T item)
    {
        int index = IndexOf(item);
        if (index < 0)
            return false;
        for (; index < count - 1; index++)
            At(index) = At(index + 1);
        RemoveLast();
        return true;
    }

    public void Clear()
    {
        if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
        {
            int first = Math.Min(count, ring.Length - head);
            Array.Clear(ring, head, first);
            Array.Clear(ring, 0, count - first);
        }

        head = 0;
        count = 0;
    }

    public void CopyTo(T[] array, int arrayIndex)
    {
        foreach (T item in this)
            array[arrayIndex++] = item;
    }

    public Enumerator GetEnumerator() => new(this, -1, 1);

    public Enumerator DescendingIterator() => new(this, count, -1);

    public override string ToString() => JavaText.FormatCollection(this);

    bool ICollection<T>.IsReadOnly => false;

    IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ref T At(int index)
    {
        Slot[] slots = ring;
        uint slot = (uint)head + (uint)index;
        if (slot >= (uint)slots.Length)
            slot -= (uint)slots.Length;
        return ref slots[slot].Value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static T Take(ref T slot)
    {
        T item = slot;
        if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
            slot = default!;
        return item;
    }

    private int IndexOf(T item)
    {
        for (int i = 0; i < count; i++)
        {
            if (EqualityComparer<T>.Default.Equals(At(i), item))
                return i;
        }

        return -1;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Grow()
    {
        Slot[] larger = new Slot[Math.Max(FirstLength, checked(ring.Length * 2))];
        int first = ring.Length - head; // it is full
        Array.Copy(ring, head, larger, 0, first);
        Array.Copy(ring, 0, larger, first, head);
        ring = larger;
        head = 0;
    }

    [DoesNotReturn]
    private static void ThrowEmpty() => throw new NoSuchElementException();

    [DoesNotReturn]
    private static void ThrowNull() => throw new ArgumentNullException("item");

    /// <summary>An array of these takes an object without the check of its type that .NET makes at every store into an array of objects</summary>
    private struct Slot
    {
        public T Value;
    }

    public struct Enumerator : IEnumerator<T>
    {
        private readonly ArrayDeque<T> deque;
        private readonly int step;
        private int index;

        internal Enumerator(ArrayDeque<T> deque, int before, int step)
        {
            this.deque = deque;
            this.step = step;
            index = before;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool MoveNext()
        {
            index += step;
            return (uint)index < (uint)deque.count;
        }

        public readonly T Current => deque.At(index);

        readonly object? IEnumerator.Current => Current;

        public readonly void Reset() => throw new NotSupportedException();

        public readonly void Dispose()
        {
        }
    }
}
