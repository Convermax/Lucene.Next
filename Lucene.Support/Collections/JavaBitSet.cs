using System.Numerics;

namespace Lucene.Support;

public class JavaBitSet : ICloneable
{
    private ulong[] words;

    public JavaBitSet() : this(64)
    {
    }

    public JavaBitSet(int numBits)
    {
        if (numBits < 0)
            throw new ArgumentOutOfRangeException(nameof(numBits), "nbits < 0: " + numBits);
        words = numBits == 0 ? [] : new ulong[((numBits - 1) >> 6) + 1];
    }

    public bool this[int index]
    {
        get
        {
            if (index < 0)
                throw new IndexOutOfRangeException("bitIndex < 0: " + index);
            int word = index >> 6;
            return word < words.Length && (words[word] & (1UL << index)) != 0;
        }
        set
        {
            if (value)
                Set(index);
            else
                Clear(index);
        }
    }

    public void Set(int index)
    {
        if (index < 0)
            throw new IndexOutOfRangeException("bitIndex < 0: " + index);
        Grow((index >> 6) + 1);
        words[index >> 6] |= 1UL << index;
    }

    public void Set(int startIndex, int endIndex)
    {
        CheckRange(startIndex, endIndex);
        for (int i = startIndex; i < endIndex; i++)
            Set(i);
    }

    public void Set(int startIndex, int endIndex, bool value)
    {
        if (value)
            Set(startIndex, endIndex);
        else
            Clear(startIndex, endIndex);
    }

    public void Clear()
    {
        Array.Clear(words);
    }

    public void Clear(int index)
    {
        if (index < 0)
            throw new IndexOutOfRangeException("bitIndex < 0: " + index);
        int word = index >> 6;
        if (word < words.Length)
            words[word] &= ~(1UL << index);
    }

    public void Clear(int startIndex, int endIndex)
    {
        CheckRange(startIndex, endIndex);
        for (int i = startIndex, end = Math.Min(endIndex, Count()); i < end; i++)
            Clear(i);
    }

    public void Flip(int index)
    {
        if (index < 0)
            throw new IndexOutOfRangeException("bitIndex < 0: " + index);
        Grow((index >> 6) + 1);
        words[index >> 6] ^= 1UL << index;
    }

    public void Flip(int startIndex, int endIndex)
    {
        CheckRange(startIndex, endIndex);
        for (int i = startIndex; i < endIndex; i++)
            Flip(i);
    }

    public void And(JavaBitSet other)
    {
        for (int i = 0; i < words.Length; i++)
            words[i] &= i < other.words.Length ? other.words[i] : 0;
    }

    public void AndNot(JavaBitSet other)
    {
        for (int i = 0, end = Math.Min(words.Length, other.words.Length); i < end; i++)
            words[i] &= ~other.words[i];
    }

    public void Or(JavaBitSet other)
    {
        Grow(other.words.Length);
        for (int i = 0; i < other.words.Length; i++)
            words[i] |= other.words[i];
    }

    public void Xor(JavaBitSet other)
    {
        Grow(other.words.Length);
        for (int i = 0; i < other.words.Length; i++)
            words[i] ^= other.words[i];
    }

    public bool IsEmpty()
    {
        return !words.AsSpan().ContainsAnyExcept(0UL);
    }

    public int Cardinality()
    {
        int result = 0;
        foreach (ulong word in words)
            result += BitOperations.PopCount(word);
        return result;
    }

    public int Count()
    {
        return words.Length * 64;
    }

    public int NextSetBit(int index)
    {
        if (index < 0)
            throw new IndexOutOfRangeException("fromIndex < 0: " + index);
        int word = index >> 6;
        if (word >= words.Length)
            return -1;
        ulong w = words[word] & (ulong.MaxValue << index);
        while (true)
        {
            if (w != 0)
                return (word << 6) + BitOperations.TrailingZeroCount(w);
            if (++word == words.Length)
                return -1;
            w = words[word];
        }
    }

    // Behind the last bit set there is always a clear one.
    public int NextClearBit(int index)
    {
        if (index < 0)
            throw new IndexOutOfRangeException("fromIndex < 0: " + index);
        int word = index >> 6;
        if (word >= words.Length)
            return index;
        ulong w = ~words[word] & (ulong.MaxValue << index);
        while (true)
        {
            if (w != 0)
                return (word << 6) + BitOperations.TrailingZeroCount(w);
            if (++word == words.Length)
                return words.Length * 64;
            w = ~words[word];
        }
    }

    public int PreviousSetBit(int index)
    {
        if (index < 0)
        {
            if (index == -1)
                return -1;
            throw new IndexOutOfRangeException("fromIndex < -1: " + index);
        }
        int word = index >> 6;
        if (word >= words.Length)
        {
            word = words.Length - 1;
            if (word < 0)
                return -1;
            index = (word << 6) + 63;
        }
        ulong w = words[word] & (ulong.MaxValue >> (63 - (index & 63)));
        while (true)
        {
            if (w != 0)
                return (word << 6) + (63 - BitOperations.LeadingZeroCount(w));
            if (--word < 0)
                return -1;
            w = words[word];
        }
    }

    public object Clone()
    {
        JavaBitSet clone = (JavaBitSet)MemberwiseClone();
        clone.words = (ulong[])words.Clone();
        return clone;
    }

    public override bool Equals(object? obj)
    {
        if (obj is not JavaBitSet other)
            return false;
        int shared = Math.Min(words.Length, other.words.Length);
        return words.AsSpan(0, shared).SequenceEqual(other.words.AsSpan(0, shared))
            && !words.AsSpan(shared).ContainsAnyExcept(0UL)
            && !other.words.AsSpan(shared).ContainsAnyExcept(0UL);
    }

    public override int GetHashCode()
    {
        ulong hash = 1234;
        for (int i = 0; i < words.Length; i++)
            hash ^= words[i] * (ulong)(i + 1);
        return (int)(hash >> 32 ^ hash);
    }

    public override string ToString()
    {
        var sb = new System.Text.StringBuilder("{");
        int i = NextSetBit(0);
        if (i != -1)
        {
            sb.Append(i);
            while (true)
            {
                if (++i < 0)
                    break;
                if ((i = NextSetBit(i)) < 0)
                    break;
                int endOfRun = NextClearBit(i);
                do
                {
                    sb.Append(", ").Append(i);
                }
                while (++i != endOfRun);
            }
        }
        sb.Append('}');
        return sb.ToString();
    }

    private static void CheckRange(int fromIndex, int toIndex)
    {
        if (fromIndex < 0)
            throw new IndexOutOfRangeException("fromIndex < 0: " + fromIndex);
        if (toIndex < 0)
            throw new IndexOutOfRangeException("toIndex < 0: " + toIndex);
        if (fromIndex > toIndex)
            throw new IndexOutOfRangeException($"fromIndex: {fromIndex} > toIndex: {toIndex}");
    }

    private void Grow(int count)
    {
        if (count > words.Length)
            Array.Resize(ref words, Math.Max(count, words.Length * 2));
    }
}
