using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Compressing;
using Org.Apache.Lucene.Codecs.Lucene90.Compressing;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util.Packed;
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

namespace Org.Apache.Lucene.Codecs.Lucene90;
public sealed class Lucene90TermVectorsFormat : Lucene90CompressingTermVectorsFormat
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene90TermVectorsFormat() : base("Lucene90TermVectorsData", "", CompressionMode.FAST, 1 << 12, 128, 10)
    {
    }
}