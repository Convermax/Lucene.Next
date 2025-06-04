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

namespace Lucene.Util;
public interface Accountable
{
    /// <summary>
    /// Returns an estimate of the JVM heap memory used by this object in bytes. The method name uses
    /// "ram" for historical reasons; only JVM heap memory should be reported. Off-heap resources such
    /// as memory-mapped files or native direct buffers should not be included. Negative values are
    /// illegal.
    /// </summary>
    long RamBytesUsed();
    /// <summary>
    /// Returns nested resources of this class. The result should be a point-in-time snapshot (to avoid
    /// race conditions).
    /// </summary>
    /// <remarks>@seeAccountables</remarks>
    ICollection<Accountable> GetChildResources()
    {
        return Collections.EmptyList<Accountable>();
    }

    /// <summary>
    /// An accountable that always returns 0
    /// </summary>
    internal static Accountable NULL_ACCOUNTABLE = new AnonymousAccountable(() => 0);

    private class AnonymousAccountable : Accountable
    {
        private Func<int> value;

        public AnonymousAccountable(Func<int> value)
        {
            this.value = value;
        }

        public long RamBytesUsed()
        {
            return value();
        }
    }
}