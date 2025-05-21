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

namespace Org.Apache.Lucene.Search;
public abstract class DocIdStream
{
    /// <summary>
    /// Sole constructor, for invocation by sub classes.
    /// </summary>
    protected DocIdStream()
    {
    }

    /// <summary>
    /// Iterate over doc IDs contained in this stream in order, calling the given {@link
    /// CheckedIntConsumer} on them. This is a terminal operation.
    /// </summary>
    public abstract void ForEach(CheckedIntConsumer<System.IO.IOException> consumer);
    /// <summary>
    /// Count the number of entries in this stream. This is a terminal operation.
    /// </summary>
    public virtual int Count()
    {
        int[] count = new int[1];
        ForEach(((doc) => count[0]++));
        return count[0];
    }
}