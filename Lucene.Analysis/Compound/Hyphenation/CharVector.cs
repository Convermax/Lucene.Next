namespace Lucene.Analysis.Compound.Hyphenation;

/// <summary>
/// <para>
/// This class implements a simple char vector with access to the underlying array.
/// </para>
/// <para>
/// This class has been taken from the Apache FOP project (http://xmlgraphics.apache.org/fop/).
/// They have been slightly modified.
/// </para>
/// </summary>
public class CharVector : ICloneable
{
    /// <summary>
    /// Capacity increment size
    /// </summary>
    private static readonly int DEFAULT_BLOCK_SIZE = 2048;
    private int blockSize;
    /// <summary>
    /// The encapsulated array
    /// </summary>
    private char[] array;
    /// <summary>
    /// Points to next free item
    /// </summary>
    private int n;
    public CharVector() : this(DEFAULT_BLOCK_SIZE)
    {
    }

    public CharVector(int capacity)
    {
        if (capacity > 0)
        {
            blockSize = capacity;
        }
        else
        {
            blockSize = DEFAULT_BLOCK_SIZE;
        }

        array = new char[blockSize];
        n = 0;
    }

    public CharVector(char[] a)
    {
        blockSize = DEFAULT_BLOCK_SIZE;
        array = a;
        n = a.Length;
    }

    public CharVector(char[] a, int capacity)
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
        n = a.Length;
    }

    /// <summary>
    /// Reset Vector but don't resize or clear elements
    /// </summary>
    public virtual void Clear()
    {
        n = 0;
    }

    public virtual CharVector Clone()
    {
        CharVector cv = new CharVector((char[])array.Clone(), blockSize);
        cv.n = this.n;
        return cv;
    }

    public virtual char[] GetArray()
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

    public virtual void Put(int index, char val)
    {
        array[index] = val;
    }

    public virtual char Get(int index)
    {
        return array[index];
    }

    public virtual int Alloc(int size)
    {
        int index = n;
        int len = array.Length;
        if (n + size >= len)
        {
            char[] aux = new char[len + blockSize];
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
            char[] aux = new char[n];
            Array.Copy(array, 0, aux, 0, n);
            array = aux;
        }
    }

    object ICloneable.Clone()
    {
        return Clone();
    }

    public char this[int index]
    {
        get
        {
            return Get(index);
        }
    }
}
