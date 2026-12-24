namespace Lucene.Analysis.Compound.Hyphenation;

/// <summary>
/// This class implements a simple byte vector with access to the underlying array. This class has
/// been taken from the Apache FOP project (http://xmlgraphics.apache.org/fop/). They have been
/// slightly modified.
/// </summary>
public class ByteVector
{
    /// <summary>
    /// Capacity increment size
    /// </summary>
    private static readonly int DEFAULT_BLOCK_SIZE = 2048;
    private int blockSize;
    /// <summary>
    /// The encapsulated array
    /// </summary>
    private byte[] array;
    /// <summary>
    /// Points to next free item
    /// </summary>
    private int n;
    public ByteVector() : this(DEFAULT_BLOCK_SIZE)
    {
    }

    public ByteVector(int capacity)
    {
        if (capacity > 0)
        {
            blockSize = capacity;
        }
        else
        {
            blockSize = DEFAULT_BLOCK_SIZE;
        }

        array = new byte[blockSize];
        n = 0;
    }

    public ByteVector(byte[] a)
    {
        blockSize = DEFAULT_BLOCK_SIZE;
        array = a;
        n = 0;
    }

    public ByteVector(byte[] a, int capacity)
    {
        if (capacity > 0)
        {
            blockSize = capacity;
        }
        else
        {
            blockSize = DEFAULT_BLOCK_SIZE;
        }

        array = a;
        n = 0;
    }

    public virtual byte[] GetArray()
    {
        return array;
    }

    /// <summary>
    /// return number of items in array
    /// </summary>
    public virtual int Length()
    {
        return n;
    }

    /// <summary>
    /// returns current capacity of array
    /// </summary>
    public virtual int Capacity()
    {
        return array.Length;
    }

    public virtual void Put(int index, byte val)
    {
        array[index] = val;
    }

    public virtual byte Get(int index)
    {
        return array[index];
    }

    /// <summary>
    /// This is to implement memory allocation in the array. Like malloc().
    /// </summary>
    public virtual int Alloc(int size)
    {
        int index = n;
        int len = array.Length;
        if (n + size >= len)
        {
            byte[] aux = new byte[len + blockSize];
            Array.Copy(array, 0, aux, 0, len);
            array = aux;
        }

        n += size;
        return index;
    }

    public virtual void TrimToSize()
    {
        if (n < array.Length)
        {
            byte[] aux = new byte[n];
            Array.Copy(array, 0, aux, 0, n);
            array = aux;
        }
    }

    public byte this[int index]
    {
        get
        {
            return Get(index);
        }
    }
}
