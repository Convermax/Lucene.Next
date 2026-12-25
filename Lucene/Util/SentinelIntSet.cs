namespace Lucene.Util;

/// <summary>
/// <para>
/// A native int hash-based set where one value is reserved to mean "EMPTY" internally. The space
/// overhead is fairly low as there is only one power-of-two sized int[] to hold the values. The set
/// is re-hashed when adding a value that would make it &gt;= 75% full. Consider extending and
/// over-riding <c>Hash(int)</c> if the values might be poor hash keys; Lucene docids should be
/// fine. The internal fields are exposed publicly to enable more efficient use at the expense of
/// better O-O principles.
/// </para>
/// <para>
/// To iterate over the integers held in this set, simply use code like this:
/// </para>
/// <code>
/// SentinelIntSet set = ...
/// for (int v : set.keys) {
///   if (v == set.emptyVal)
///     continue;
///   //use v...
/// }
/// </code>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class SentinelIntSet
{
    /// <summary>
    /// A power-of-2 over-sized array holding the integers in the set along with empty values.
    /// </summary>
    public int[] Keys;
    public int Count;
    public readonly int EmptyVal;
    /// <summary>
    /// the count at which a rehash should be done
    /// </summary>
    public int RehashCount;
    /// <summary>
    /// </summary>
    /// <param name = "size">The minimum number of elements this set should be able to hold without rehashing
    ///     (i.e. the slots are guaranteed not to change)</param>
    /// <param name = "emptyVal">The integer value to use for EMPTY</param>
    public SentinelIntSet(int size, int emptyVal)
    {
        this.EmptyVal = emptyVal;
        int tsize = Math.Max(BitUtil.NextHighestPowerOfTwo(size), 1);
        RehashCount = tsize - (tsize >> 2);
        if (size >= RehashCount)
        {
            // should be able to hold "size" w/o re-hashing
            tsize <<= 1;
            RehashCount = tsize - (tsize >> 2);
        }

        Keys = new int[tsize];
        if (emptyVal != 0)
            Clear();
    }

    public virtual void Clear()
    {
        Arrays.Fill(Keys, EmptyVal);
        Count = 0;
    }

    /// <summary>
    /// (internal) Return the hash for the key. The default implementation just returns the key, which
    /// is not appropriate for general purpose use.
    /// </summary>
    public virtual int Hash(int key)
    {
        return key;
    }

    /// <summary>
    /// (internal) Returns the slot for this key
    /// </summary>
    public virtual int GetSlot(int key)
    {
        if (Asserts.Enabled && !(key != EmptyVal))
            throw new InvalidOperationException("key!=emptyVal");
        int h = Hash(key);
        int s = h & (Keys.Length - 1);
        if (Keys[s] == key || Keys[s] == EmptyVal)
            return s;
        int increment = (h >> 7) | 1;
        do
        {
            s = (s + increment) & (Keys.Length - 1);
        }
        while (Keys[s] != key && Keys[s] != EmptyVal);
        return s;
    }

    /// <summary>
    /// (internal) Returns the slot for this key, or -slot-1 if not found
    /// </summary>
    public virtual int Find(int key)
    {
        if (Asserts.Enabled && !(key != EmptyVal))
            throw new InvalidOperationException("key!=emptyVal");
        int h = Hash(key);
        int s = h & (Keys.Length - 1);
        if (Keys[s] == key)
            return s;
        if (Keys[s] == EmptyVal)
            return -s - 1;
        int increment = (h >> 7) | 1;
        for (; ; )
        {
            s = (s + increment) & (Keys.Length - 1);
            if (Keys[s] == key)
                return s;
            if (Keys[s] == EmptyVal)
                return -s - 1;
        }
    }

    /// <summary>
    /// Does this set contain the specified integer?
    /// </summary>
    public virtual bool Exists(int key)
    {
        return Find(key) >= 0;
    }

    /// <summary>
    /// Puts this integer (key) in the set, and returns the slot index it was added to. It rehashes if
    /// adding it would make the set more than 75% full.
    /// </summary>
    public virtual int Put(int key)
    {
        int s = Find(key);
        if (s < 0)
        {
            Count++;
            if (Count >= RehashCount)
            {
                Rehash();
                s = GetSlot(key);
            }
            else
            {
                s = -s - 1;
            }

            Keys[s] = key;
        }

        return s;
    }

    /// <summary>
    /// (internal) Rehashes by doubling <c>int[] key</c> and filling with the old values.
    /// </summary>
    public virtual void Rehash()
    {
        int newSize = Keys.Length << 1;
        int[] oldKeys = Keys;
        Keys = new int[newSize];
        if (EmptyVal != 0)
            Arrays.Fill(Keys, EmptyVal);
        foreach (int key in oldKeys)
        {
            if (key == EmptyVal)
                continue;
            int newSlot = GetSlot(key);
            Keys[newSlot] = key;
        }

        RehashCount = newSize - (newSize >> 2);
    }

    /// <summary>
    /// Return the memory footprint of this class in bytes.
    /// </summary>
    public virtual long RamBytesUsed => RamUsageEstimator.AlignObjectSize(sizeof(int) * 3 + RamUsageEstimator.NumBytesObjectRef) + RamUsageEstimator.SizeOf(Keys);
}
