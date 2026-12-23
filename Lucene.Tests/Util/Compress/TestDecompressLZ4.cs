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

    public virtual void TestDecompressOffsetBeyondOutput()
    {
        // A match offset must not point before the start of the output, otherwise the match would
        // reference bytes that this call never decompressed.
        byte[] input = new byte[] {  /* token: 0 literals, match length 4 (MIN_MATCH) */ 0x0, /* offset 8, which is greater than the 0 bytes decompressed so far */ 8, 0, /* last literals */  /* token */ 7 << 4, /* literals */ 0, 0, 0, 0, 0, 0, 0 };

        byte[] output = new byte[18];

        var e = ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), () => LZ4.Decompress(new ByteArrayDataInput(input), output.Length, output, 0));
        AssertEquals("match offset 8 is invalid, only 0 bytes are available", e.GetMessage());
    }

    public virtual void TestDecompressOffsetBeyondOutputWithDictionary()
    {
        // With a preset dictionary the match offset may reach into the dictionary that the caller
        // placed in dest[dOff-dictLen:dOff], so the bound is dOff, not the number of bytes that this
        // call decompressed.
        byte[] input = new byte[] {  /* token: 0 literals, match length 4 (MIN_MATCH) */ 0x0, /* offset 5, one byte past the 4-byte dictionary */ 5, 0, /* last literals */  /* token */ 7 << 4, /* literals */ 0, 0, 0, 0, 0, 0, 0 };

        byte[] output = new byte[22];
        int dictLen = 4;

        var e = ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), () => LZ4.Decompress(new ByteArrayDataInput(input), 18, output, dictLen));
        AssertEquals("match offset 5 is invalid, only 4 bytes are available", e.GetMessage());
    }
}