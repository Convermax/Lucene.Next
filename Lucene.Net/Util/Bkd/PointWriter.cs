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

namespace Org.Apache.Lucene.Util.Bkd;
public interface PointWriter : IDisposable
{
    /// <summary>
    /// Add a new point from the packed value and docId
    /// </summary>
    void Append(byte[] packedValue, int docID);
    /// <summary>
    /// Add a new point from a {@link PointValue}
    /// </summary>
    void Append(PointValue pointValue);
    /// <summary>
    /// Returns a {@link PointReader} iterator to step through all previously added points
    /// </summary>
    PointReader GetReader(long startPoint, long length);
    /// <summary>
    /// Return the number of points in this writer
    /// </summary>
    long Count();
    /// <summary>
    /// Removes any temp files behind this writer
    /// </summary>
    void Destroy();
}