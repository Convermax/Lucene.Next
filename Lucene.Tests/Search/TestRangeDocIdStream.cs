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
public class TestRangeDocIdStream : BaseDocIdStreamTestCase
{
    protected override int[] RandomDocs()
    {
        int min = Random().NextInt(1000);
        int[] docs = new int[TestUtil.NextInt(Random(), 1, 300)];
        for (int i = 0; i < docs.Length; ++i)
        {
            docs[i] = min + i;
        }

        return docs;
    }

    protected override DocIdStream NewStream(int[] docs)
    {
        return new RangeDocIdStream(docs[0], docs[docs.Length - 1] + 1);
    }

    public virtual void TestIntoArrayFillsArray()
    {
        RangeDocIdStream stream = new RangeDocIdStream(42, 100);
        int[] array = new int[16];
        int o = array.Length;
        int count = array.Length;
        for (int i = 42; i < 100; ++i)
        {
            if (o == count)
            {
                count = stream.IntoArray(array);
                o = 0;
                // Unlike what the DocIdStream contract allows, ranges always fill the array
                if (100 - i >= array.Length)
                {
                    AssertEquals(array.Length, count);
                }
            }

            AssertEquals(i, array[o++]);
        }

        AssertEquals(count, o);
    }

}