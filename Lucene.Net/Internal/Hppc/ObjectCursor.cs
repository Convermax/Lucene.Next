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

namespace Org.Apache.Lucene.Internal.Hppc;
public sealed class ObjectCursor<VType>
{
    /// <summary>
    /// The current value's index in the container this cursor belongs to. The meaning of this index is
    /// defined by the container (usually it will be an index in the underlying storage buffer).
    /// </summary>
    public int index;
    /// <summary>
    /// The current value.
    /// </summary>
    public VType value;
    public override string ToString()
    {
        return "[cursor, index: " + index + ", value: " + value + "]";
    }
}