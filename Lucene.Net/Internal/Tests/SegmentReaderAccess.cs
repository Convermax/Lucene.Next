using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Internal.Tests;
public interface SegmentReaderAccess
{
    /// <summary>
    /// </summary>
    /// <returns>Returns the package-private {@code SegmentCoreReaders} associated with the segment
    ///     reader. We don't use the actual type anywhere, so just return it as an object, without
    ///     type.</returns>
    object GetCore(SegmentReader segmentReader);
}