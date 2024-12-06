using static Lucene.Codecs.Lucene104.Lucene104PostingsFormat;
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

namespace Lucene.Codecs.Lucene90.Tests;
public class MockTermStateFactory
{
    /// <summary>
    /// Creates an empty {@link IntBlockTermState}.
    /// </summary>
    public static Lucene.Codecs.Lucene912.Lucene912PostingsFormat.IntBlockTermState Create()
    {
        return new Lucene.Codecs.Lucene912.Lucene912PostingsFormat.IntBlockTermState();
    }
}