using System.Collections;
using Lucene.Util;
using static Lucene.Internal.Hppc.HashContainers;

namespace Lucene.Internal.Hppc;

/// <summary>
/// <para>
/// An array-backed list of <c>int</c>.
/// </para>
/// <para>
/// Mostly forked and trimmed from com.carrotsearch.hppc.IntArrayList
/// </para>
/// <para>
/// github: https://github.com/carrotsearch/hppc release 0.10.0
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class IntArrayList : IEnumerable<IntCursor>, ICloneable, Accountable
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(IntArrayList));
    /// <summary>
    /// An immutable empty buffer (array).
    /// </summary>
    public static readonly int[] EMPTY_ARRAY = new int[0];
    /// <summary>
    /// Internal array for storing the list. The array may be larger than the current size (<see cref="Size()"/>).
    /// </summary>
    public int[] buffer;
    /// <summary>
    /// Current number of elements stored in <c>Buffer</c>.
    /// </summary>
    public int elementsCount;
    /// <summary>
    /// New instance with sane defaults.
    /// </summary>
    public IntArrayList() : this(DEFAULT_EXPECTED_ELEMENTS)
    {
    }

    /// <summary>
    /// New instance with sane defaults.
    /// </summary>
    /// <param name = "expectedElements">The expected number of elements guaranteed not to cause buffer
    ///     expansion (inclusive).</param>
    public IntArrayList(int expectedElements)
    {
        buffer = new int[expectedElements];
    }

    /// <summary>
    /// Creates a new list from the elements of another list in its iteration order.
    /// </summary>
    public IntArrayList(IntArrayList list) : this(list.Size())
    {
        AddAll(list);
    }

    public virtual void Add(int e1)
    {
        EnsureBufferSpace(1);
        buffer[elementsCount++] = e1;
    }

    /// <summary>
    /// Add all elements from a range of given array to the list.
    /// </summary>
    public virtual void Add(int[] elements, int start, int length)
    {
        if (Asserts.Enabled && !(length >= 0))
            throw new InvalidOperationException("Length must be >= 0");
        EnsureBufferSpace(length);
        Array.Copy(elements, start, buffer, elementsCount, length);
        elementsCount += length;
    }

    // Vararg-signature method for adding elements at the end of the list.
    //
    // <p><b>This method is handy, but costly if used in tight loops (anonymous array passing)</b>
     /*  */
    /// <summary>
    /// <para>
    /// Vararg-signature method for adding elements at the end of the list.
    /// </para>
    /// <para>
    /// <b>This method is handy, but costly if used in tight loops (anonymous array passing)</b>
    /// </para>
    /// </summary>
    public void Add(params int[] elements)
    {
        Add(elements, 0, elements.Length);
    }

    /// <summary>
    /// Adds all elements from another list.
    /// </summary>
    public virtual int AddAll(IntArrayList list)
    {
        int size = list.Count();
        EnsureBufferSpace(size);
        foreach (IntCursor cursor in list)
        {
            Add(cursor.value);
        }

        return size;
    }

    /// <summary>
    /// Adds all elements from another iterable.
    /// </summary>
    public virtual int AddAll(IEnumerable<IntCursor> iterable)
    {
        int size = 0;
        foreach (IntCursor cursor in iterable)
        {
            Add(cursor.value);
            size++;
        }

        return size;
    }

    public virtual void Insert(int index, int e1)
    {
        if (Asserts.Enabled && !(index >= 0 && index <= Size()))
            throw new InvalidOperationException("Index " + index + " out of bounds [" + 0 + ", " + Size() + "].");
        EnsureBufferSpace(1);
        Array.Copy(buffer, index, buffer, index + 1, elementsCount - index);
        buffer[index] = e1;
        elementsCount++;
    }

    public virtual int Get(int index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < Size()))
            throw new InvalidOperationException("Index " + index + " out of bounds [" + 0 + ", " + Size() + ").");
        return buffer[index];
    }

    public virtual int Set(int index, int e1)
    {
        if (Asserts.Enabled && !(index >= 0 && index < Size()))
            throw new InvalidOperationException("Index " + index + " out of bounds [" + 0 + ", " + Size() + ").");
        int v = buffer[index];
        buffer[index] = e1;
        return v;
    }

    /// <summary>
    /// Removes the element at the specified position in this container and returns it.
    /// </summary>
    public virtual int RemoveAt(int index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < Size()))
            throw new InvalidOperationException("Index " + index + " out of bounds [" + 0 + ", " + Size() + ").");
        int v = buffer[index];
        Array.Copy(buffer, index + 1, buffer, index, --elementsCount - index);
        return v;
    }

    /// <summary>
    /// Removes and returns the last element of this list.
    /// </summary>
    public virtual int RemoveLast()
    {
        if (Asserts.Enabled && !(!IsEmpty()))
            throw new InvalidOperationException("List is empty");
        return buffer[--elementsCount];
    }

    /// <summary>
    /// Removes from this list all the elements with indexes between <c>fromIndex</c>, inclusive,
    /// and <c>toIndex</c>, exclusive.
    /// </summary>
    public virtual void RemoveRange(int fromIndex, int toIndex)
    {
        if (Asserts.Enabled && !(fromIndex >= 0 && fromIndex <= Size()))
            throw new InvalidOperationException("Index " + fromIndex + " out of bounds [" + 0 + ", " + Size() + ").");
        if (Asserts.Enabled && !(toIndex >= 0 && toIndex <= Size()))
            throw new InvalidOperationException("Index " + toIndex + " out of bounds [" + 0 + ", " + Size() + "].");
        if (Asserts.Enabled && !(fromIndex <= toIndex))
            throw new InvalidOperationException("fromIndex must be <= toIndex: " + fromIndex + ", " + toIndex);
        Array.Copy(buffer, toIndex, buffer, fromIndex, elementsCount - toIndex);
        int count = toIndex - fromIndex;
        elementsCount -= count;
    }

    /// <summary>
    /// Removes the first element that equals <c>e</c>, returning whether an element has been
    /// removed.
    /// </summary>
    public virtual bool RemoveElement(int e)
    {
        return RemoveFirst(e) != -1;
    }

    /// <summary>
    /// Removes the first element that equals <c>e1</c>, returning its deleted position or <c>-1</c> if the element was not found.
    /// </summary>
    public virtual int RemoveFirst(int e1)
    {
        int index = IndexOf(e1);
        if (index >= 0)
            RemoveAt(index);
        return index;
    }

    /// <summary>
    /// Removes the last element that equals <c>e1</c>, returning its deleted position or <c>-1</c> if the element was not found.
    /// </summary>
    public virtual int RemoveLast(int e1)
    {
        int index = LastIndexOf(e1);
        if (index >= 0)
            RemoveAt(index);
        return index;
    }

    /// <summary>
    /// Removes all occurrences of <c>e</c> from this collection.
    /// </summary>
    /// <param name="e">Element to be removed from this collection, if present.</param>
    /// <returns>The number of removed elements as a result of this call.</returns>
    public virtual int RemoveAll(int e)
    {
        int to = 0;
        for (int from = 0; from < elementsCount; from++)
        {
            if (e == buffer[from])
            {
                continue;
            }

            if (to != from)
            {
                buffer[to] = buffer[from];
            }

            to++;
        }

        int deleted = elementsCount - to;
        this.elementsCount = to;
        return deleted;
    }

    public virtual bool Contains(int e1)
    {
        return IndexOf(e1) >= 0;
    }

    public virtual int IndexOf(int e1)
    {
        for (int i = 0; i < elementsCount; i++)
        {
            if (e1 == buffer[i])
            {
                return i;
            }
        }

        return -1;
    }

    public virtual int LastIndexOf(int e1)
    {
        for (int i = elementsCount - 1; i >= 0; i--)
        {
            if (e1 == buffer[i])
            {
                return i;
            }
        }

        return -1;
    }

    public virtual bool IsEmpty()
    {
        return elementsCount == 0;
    }

    /// <summary>
    /// Ensure this container can hold at least the given number of elements without resizing its
    /// buffers.
    /// </summary>
    /// <param name = "expectedElements">The total number of elements, inclusive.</param>
    public virtual void EnsureCapacity(int expectedElements)
    {
        if (expectedElements > buffer.Length)
        {
            EnsureBufferSpace(expectedElements - Size());
        }
    }

    /// <summary>
    /// Ensures the internal buffer has enough free slots to store <c>expectedAdditions</c>.
    /// Increases internal buffer size if needed.
    /// </summary>
    protected virtual void EnsureBufferSpace(int expectedAdditions)
    {
        if (elementsCount + expectedAdditions > buffer.Length)
        {
            this.buffer = ArrayUtil.Grow(buffer, elementsCount + expectedAdditions);
        }
    }

    /// <summary>
    /// Truncate or expand the list to the new size. If the list is truncated, the buffer will not be
    /// reallocated (use <see cref="TrimToSize()"/> if you need a truncated buffer), but the truncated
    /// values will be reset to the default value (zero). If the list is expanded, the elements beyond
    /// the current size are initialized with JVM-defaults (zero or <c>null</c> values).
    /// </summary>
    public virtual void Resize(int newSize)
    {
        if (newSize <= buffer.Length)
        {
            if (newSize < elementsCount)
            {
                Arrays.Fill(buffer, newSize, elementsCount, 0);
            }
            else
            {
                Arrays.Fill(buffer, elementsCount, newSize, 0);
            }
        }
        else
        {
            EnsureCapacity(newSize);
        }

        this.elementsCount = newSize;
    }

    public virtual int Size()
    {
        return elementsCount;
    }

    /// <summary>
    /// Trim the internal buffer to the current size.
    /// </summary>
    public virtual void TrimToSize()
    {
        if (Size() != this.buffer.Length)
        {
            this.buffer = ToArray();
        }
    }

    /// <summary>
    /// Sets the number of stored elements to zero. Initializes the internal storage array to default
    /// values. To clear the list without cleaning the buffer, simply set the <c>ElementsCount</c>
    /// field to zero.
    /// </summary>
    public virtual void Clear()
    {
        Arrays.Fill(buffer, 0, elementsCount, 0);
        this.elementsCount = 0;
    }

    /// <summary>
    /// Sets the number of stored elements to zero and releases the internal storage array.
    /// </summary>
    public virtual void Release()
    {
        this.buffer = EMPTY_ARRAY;
        this.elementsCount = 0;
    }

    /// <summary>
    /// The returned array is sized to match exactly the number of elements of the stack.
    /// </summary>
    public virtual int[] ToArray()
    {
        return ArrayUtil.CopyOfSubArray(buffer, 0, elementsCount);
    }

    /// <summary>
    /// Clone this object. The returned clone will reuse the same hash function and array resizing
    /// strategy.
    /// </summary>
    public virtual IntArrayList Clone()
    {
        try
        {
            IntArrayList cloned = (IntArrayList)base.MemberwiseClone();
            cloned.buffer = (int[])buffer.Clone();
            return cloned;
        }
        catch (CloneNotSupportedException e)
        {
            throw new Exception(nameof(CloneNotSupportedException), e);
        }
    }

    public override int GetHashCode()
    {
        int h = 1, max = elementsCount;
        for (int i = 0; i < max; i++)
        {
            h = 31 * h + BitMixer.Mix(this.buffer[i]);
        }

        return h;
    }

    /// <summary>
    /// Returns <c>true</c> only if the other object is an instance of the same class and with
    /// the same elements.
    /// </summary>
    public override bool Equals(object obj)
    {
        return (this == obj) || (obj != null && GetType() == obj.GetType() && EqualElements(GetType().Cast<IntArrayList>(obj)));
    }

    /// <summary>
    /// Compare index-aligned elements against another <see cref="Lucene.Internal.Hppc.IntArrayList"/>.
    /// </summary>
    protected internal virtual bool EqualElements(IntArrayList other)
    {
        int max = Size();
        if (other.Count() != max)
        {
            return false;
        }

        for (int i = 0; i < max; i++)
        {
            if (!(Get(i) == other[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Convert the contents of this list to a human-friendly string.
    /// </summary>
    public override string ToString()
    {
        return Arrays.ToString(this.ToArray());
    }

    public virtual long RamBytesUsed()
    {
        return BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(buffer);
    }

    /// <summary>
    /// Returns a stream of all the elements contained in this list.
    /// </summary>
    public virtual IntStream Stream()
    {
        return Arrays.Stream(buffer, 0, Size());
    }

    /// <summary>
    /// Sorts the elements in this list and returns this list.
    /// </summary>
    public virtual IntArrayList Sort()
    {
        Arrays.Sort(buffer, 0, elementsCount);
        return this;
    }

    /// <summary>
    /// Reverses the elements in this list and returns this list.
    /// </summary>
    public virtual IntArrayList Reverse()
    {
        for (int i = 0, mid = elementsCount >> 1, j = elementsCount - 1; i < mid; i++, j--)
        {
            int tmp = buffer[i];
            buffer[i] = buffer[j];
            buffer[j] = tmp;
        }

        return this;
    }

    /// <summary>
    /// An iterator implementation for <see cref="Lucene.Internal.Hppc.IntArrayList.GetEnumerator"/>.
    /// </summary>
    internal sealed class ValueIterator : AbstractIterator<IntCursor>
    {
        private readonly IntCursor cursor;
        private readonly int[] buffer;
        private readonly int size;
        public ValueIterator(int[] buffer, int size)
        {
            this.cursor = new IntCursor();
            this.cursor.index = -1;
            this.size = size;
            this.buffer = buffer;
        }

        protected override IntCursor Fetch()
        {
            if (cursor.index + 1 == size)
                return Done();
            cursor.value = buffer[++cursor.index];
            return cursor;
        }
    }

    public virtual IPeekableEnumerator<IntCursor> GetPeekableEnumerator()
    {
        return new ValueIterator(buffer, Size());
    }

    public virtual IPeekableEnumerator<IntCursor> GetEnumerator()
    {
        return GetPeekableEnumerator();
    }

    IEnumerator<IntCursor> IEnumerable<IntCursor>.GetEnumerator()
    {
        return GetEnumerator();
    }
    /*  */
    // Create a list from a variable number of arguments or an array of <code>int</code>. The elements
    // are copied from the argument to the internal buffer.
     /*  */
    /// <summary>
    /// Create a list from a variable number of arguments or an array of <c>int</c>. The elements
    /// are copied from the argument to the internal buffer.
    /// </summary>
    public static IntArrayList From(params int[] elements)
    {
        IntArrayList list = new IntArrayList(elements.Length);
        list.Add(elements);
        return list;
    }

    /// <summary>
    /// Clone this object. The returned clone will reuse the same hash function and array resizing
    /// strategy.
    /// </summary>
    object ICloneable.Clone()
    {
        return Clone();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public int this[int index]
    {
        get
        {
            return Get(index);
        }

        set
        {
            Set(index, value);
        }
    }
}
