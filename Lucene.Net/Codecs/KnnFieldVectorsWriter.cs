using Lucene.Util;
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

namespace Lucene.Codecs;
public abstract class KnnFieldVectorsWriter<T> : KnnFieldVectorsWriter, Accountable
{
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected KnnFieldVectorsWriter()
    {
    }

    /// <summary>
    /// Add new docID with its vector value to the given field for indexing. Doc IDs must be added in
    /// increasing order.
    /// </summary>
    public abstract void AddValue(int docID, T vectorValue);
    /// <summary>
    /// Used to copy values being indexed to internal storage.
    /// </summary>
    /// <param name = "vectorValue">an array containing the vector value to add</param>
    /// <returns>a copy of the value; a new array</returns>
    public abstract T CopyValue(T vectorValue);
    public abstract long RamBytesUsed();
}

public interface KnnFieldVectorsWriter
{

}