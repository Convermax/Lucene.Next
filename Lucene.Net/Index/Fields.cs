using Org.Apache.Lucene.Codecs;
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

namespace Org.Apache.Lucene.Index;
public abstract class Fields : IEnumerable<string>
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected Fields()
    {
    }

    /// <summary>
    /// Returns an iterator that will step through all fields names. This will not return null.
    /// </summary>
    public abstract IEnumerator<string> GetEnumerator();
    /// <summary>
    /// Get the {@link Terms} for this field. This will return null if the field does not exist.
    /// </summary>
    public abstract Terms Terms(string field);
    /// <summary>
    /// Returns the number of fields or -1 if the number of distinct field names is unknown. If &gt;=
    /// 0, {@link #iterator} will return as many field names.
    /// </summary>
    public abstract int Size();
    /// <summary>
    /// Zero-length {@code Fields} array.
    /// </summary>
    public static readonly Fields[] EMPTY_ARRAY = new Fields[0];
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}