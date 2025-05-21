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

namespace Org.Apache.Lucene.Util;
public interface SortableBytesRefArray
{
    /// <summary>
    /// Append a new value
    /// </summary>
    int Append(BytesRef bytes);
    /// <summary>
    /// Clear all previously stored values
    /// </summary>
    void Clear();
    /// <summary>
    /// Returns the number of values appended so far
    /// </summary>
    int Size();
    /// <summary>
    /// Sort all values by the provided comparator and return an iterator over the sorted values
    /// </summary>
    BytesRefIterator GetEnumerator(IComparer<BytesRef> comp);
}