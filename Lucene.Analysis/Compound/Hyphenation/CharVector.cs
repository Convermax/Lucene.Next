using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Analysis.Compound.Hyphenation;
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

    object System.ICloneable.Clone()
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