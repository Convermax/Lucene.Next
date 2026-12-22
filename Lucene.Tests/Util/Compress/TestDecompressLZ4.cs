using Lucene.Store;
using Lucene.Tests.Util;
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

namespace Lucene.Util.Compress;
public class TestDecompressLZ4 : LuceneTestCase
{
    public virtual void TestDecompressOffset0()
    {
        byte[] input = new byte[]
        {
            0xE,
            0,
            0,
            7 << 4,
            0,
            0,
            0,
            0,
            0,
            0,
            0
        };
        byte[] output = new byte[18];
        var e = AssertThrows<System.IO.IOException>(typeof(System.IO.IOException), (() => LZ4.Decompress(new ByteArrayDataInput(input), output.Length, output, 0)));
        AssertEquals("offset 0 is invalid", e.GetMessage());
    }
}