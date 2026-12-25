namespace Lucene.Util;

/// <summary>
/// Acts like forever growing T[], but internally uses a circular buffer to reuse instances of T.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class RollingBuffer
{
    /// <summary>
    /// Implement to reset an instance
    /// </summary>
    public interface IResettable
    {
        void Reset();
    }
}

/// <summary>
/// Acts like forever growing T[], but internally uses a circular buffer to reuse instances of T.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class RollingBuffer<T>
    where T : RollingBuffer.IResettable
{
    private T[] buffer = (T[])(new T[8]);
    // Next array index to write to:
    private int nextWrite;
    // Next position to write:
    private int nextPos;
    // How many valid Position are held in the
    // array:
    private int count;
    private Func<T> deleg;

    public RollingBuffer(Func<T> deleg)
    {
        this.deleg = deleg;
        for (int idx = 0; idx < buffer.Length; idx++)
        {
            buffer[idx] = NewInstance();
        }
    }

    protected virtual T NewInstance() => this.deleg();
    public virtual void Reset()
    {
        nextWrite--;
        while (count > 0)
        {
            if (nextWrite == -1)
            {
                nextWrite = buffer.Length - 1;
            }

            buffer[nextWrite--].Reset();
            count--;
        }

        nextWrite = 0;
        nextPos = 0;
        count = 0;
    }

    // For assert:
    private bool InBounds(int pos)
    {
        return pos < nextPos && pos >= nextPos - count;
    }

    private int GetIndex(int pos)
    {
        int index = nextWrite - (nextPos - pos);
        if (index < 0)
        {
            index += buffer.Length;
        }

        return index;
    }

    /// <summary>
    /// Get T instance for this absolute position; this is allowed to be arbitrarily far "in the
    /// future" but cannot be before the last freeBefore.
    /// </summary>
    public virtual T Get(int pos)
    {
        // System.out.println("RA.get pos=" + pos + " nextPos=" + nextPos + " nextWrite=" + nextWrite +
        // " count=" + count);
        while (pos >= nextPos)
        {
            if (count == buffer.Length)
            {
                T[] newBuffer = (T[])(new T[ArrayUtil.Oversize(1 + count, RamUsageEstimator.NUM_BYTES_OBJECT_REF)]);
                // System.out.println("  grow length=" + newBuffer.length);
                Array.Copy(buffer, nextWrite, newBuffer, 0, buffer.Length - nextWrite);
                Array.Copy(buffer, 0, newBuffer, buffer.Length - nextWrite, nextWrite);
                for (int i = buffer.Length; i < newBuffer.Length; i++)
                {
                    newBuffer[i] = NewInstance();
                }

                nextWrite = buffer.Length;
                buffer = newBuffer;
            }

            if (nextWrite == buffer.Length)
            {
                nextWrite = 0;
            }

            // Should have already been reset:
            nextWrite++;
            nextPos++;
            count++;
        }

        if (Asserts.Enabled && !InBounds(pos))
            throw new InvalidOperationException("pos=" + pos + " nextPos=" + nextPos + " count=" + count);
        int index = GetIndex(pos);
        // System.out.println("  pos=" + pos + " nextPos=" + nextPos + " -> index=" + index);
        // assert buffer[index].pos == pos;
        return buffer[index];
    }

    /// <summary>
    /// Returns the maximum position looked up, or -1 if no position has been looked up since
    /// reset/init.
    /// </summary>
    public virtual int GetMaxPos()
    {
        return nextPos - 1;
    }

    /// <summary>
    /// Returns how many active positions are in the buffer.
    /// </summary>
    public virtual int GetBufferSize()
    {
        return count;
    }

    public virtual void FreeBefore(int pos)
    {
        int toFree = count - (nextPos - pos);
        if (Asserts.Enabled && !(toFree >= 0))
            throw new InvalidOperationException("toFree>=0");
        if (Asserts.Enabled && !(toFree <= count))
            throw new InvalidOperationException("toFree=" + toFree + " count=" + count);
        int index = nextWrite - count;
        if (index < 0)
        {
            index += buffer.Length;
        }

        for (int i = 0; i < toFree; i++)
        {
            if (index == buffer.Length)
            {
                index = 0;
            }

            // System.out.println("  fb idx=" + index);
            buffer[index].Reset();
            index++;
        }

        count -= toFree;
    }

    public T this[int pos]
    {
        get
        {
            return Get(pos);
        }
    }
}
