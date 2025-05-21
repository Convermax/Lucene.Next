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
public interface Accountable
{
    /// <summary>
    /// Return the memory usage of this object in bytes. Negative values are illegal.
    /// </summary>
    long RamBytesUsed();
    /// <summary>
    /// Returns nested resources of this class. The result should be a point-in-time snapshot (to avoid
    /// race conditions).
    /// </summary>
    /// <remarks>@seeAccountables</remarks>
    Collection<Accountable> GetChildResources()
    {
        return Collections.EmptyList();
    }

    /// <summary>
    /// An accountable that always returns 0
    /// </summary>
    internal Accountable NULL_ACCOUNTABLE = (() => 0);
}