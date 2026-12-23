using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Tests.Search;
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

namespace Lucene.Search;
public class TestBitSetDocIdStream : BaseDocIdStreamTestCase
{
    protected override int[] RandomDocs()
    {
        int min = Random().NextInt(1000);
        int length = Random().NextInt(300);
        // From fully dense to ~10% dense
        int inverseDensity = TestUtil.NextInt(Random(), 1, 10);
        int[] docs = new int[length];
        int numDocs = 0;
        for (int i = 0; i < length; ++i)
        {
            if (Random().NextInt(inverseDensity) == 0)
            {
                docs[numDocs++] = min + i;
            }
        }

        return ArrayUtil.CopyOfSubArray(docs, 0, numDocs);
    }

    protected override DocIdStream NewStream(int[] docs)
    {
        // The bit set may start before the first doc and end after the last doc
        int first = docs.Length == 0 ? Random().NextInt(1000) : docs[0];
        int end = docs.Length == 0 ? first : docs[docs.Length - 1] + 1;
        int offset = first - Random().NextInt(Math.Min(first, 100) + 1);
        FixedBitSet bitSet = new FixedBitSet(end - offset + Random().NextInt(100));
        foreach (int doc in docs)
        {
            bitSet.Set(doc - offset);
        }

        return new BitSetDocIdStream(bitSet, offset);
    }
}