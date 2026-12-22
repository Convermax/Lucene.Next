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

namespace Lucene.Util.Fst;
public class TestFSTSuffixNodeCache : LuceneTestCase
{
    public virtual void TestCopyFallbackNodeBytes()
    {
        // we don't need the FSTCompiler in this test
        FSTSuffixNodeCache<object> suffixCache = new FSTSuffixNodeCache<object>(null, 1);
        FSTSuffixNodeCache<Object>.PagedGrowableHash primaryHashTable = new FSTSuffixNodeCache<Object>.PagedGrowableHash(suffixCache);
        FSTSuffixNodeCache<Object>.PagedGrowableHash fallbackHashTable = new FSTSuffixNodeCache<Object>.PagedGrowableHash(suffixCache);
        int nodeLength = AtLeast(500);
        long fallbackHashSlot = 1;
        byte[] fallbackBytes = RandomBytes.RandomBytesOfLength(Random(), nodeLength);
        fallbackHashTable.CopyNodeBytes(fallbackHashSlot, fallbackBytes, nodeLength);
        // check if the bytes we wrote are the same as the original bytes
        byte[] storedBytes = fallbackHashTable.GetBytes(fallbackHashSlot, nodeLength);
        for (int i = 0; i < nodeLength; i++)
        {
            AssertEquals("byte @ index=" + i, fallbackBytes[i], storedBytes[i]);
        }

        long primaryHashSlot = 2;
        primaryHashTable.CopyFallbackNodeBytes(primaryHashSlot, fallbackHashTable, fallbackHashSlot, nodeLength);
        // check if the bytes we copied are the same as the original bytes
        byte[] copiedBytes = primaryHashTable.GetBytes(primaryHashSlot, nodeLength);
        for (int i = 0; i < nodeLength; i++)
        {
            AssertEquals("byte @ index=" + i, fallbackBytes[i], copiedBytes[i]);
        }
    }
}