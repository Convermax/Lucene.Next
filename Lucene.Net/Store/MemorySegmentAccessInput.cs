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

namespace Org.Apache.Lucene.Store;
public interface MemorySegmentAccessInput : RandomAccessInput, ICloneable
{
    /// <summary>
    /// Returns the memory segment for a given position and length, or null.
    /// </summary>
    MemorySegment SegmentSliceOrNull(long pos, long len);
    MemorySegmentAccessInput Clone();
}