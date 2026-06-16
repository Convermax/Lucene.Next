using Lucene.Store;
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

namespace Lucene.Index;
public record StoredFieldDataInput(Lucene.Store.DataInput @in, int length)
{
    /// <summary>
    /// Creates a StoredFieldDataInput from a ByteArrayDataInput
    /// </summary>
    public StoredFieldDataInput(ByteArrayDataInput byteArrayDataInput) : this(byteArrayDataInput, byteArrayDataInput.Length())
    {
    }

    /// <summary>
    /// Returns the data input
    /// </summary>
    public virtual Lucene.Store.DataInput GetDataInput()
    {
        return @in;
    }

    /// <summary>
    /// Returns the length of the data input
    /// </summary>
    public virtual int GetLength()
    {
        return length;
    }
}