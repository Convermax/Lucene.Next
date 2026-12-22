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

namespace Lucene.Util;
public class TestFrequencyTrackingRingBuffer : LuceneTestCase
{
    private static void AssertBuffer(FrequencyTrackingRingBuffer buffer, int maxSize, int sentinel, IList<int> items)
    {
        IList<int> recentItems;
        if (items.Count <= maxSize)
        {
            recentItems = new List<int>();
            for (int i = items.Count; i < maxSize; ++i)
            {
                recentItems.Add(sentinel);
            }

            recentItems.AddAll(items);
        }
        else
        {
            recentItems = items.SubList(items.Count - maxSize, items.Count);
        }

        Dictionary<int, int> expectedFrequencies = new Dictionary<int, int>();
        foreach (int item in recentItems)
        {
            int? freq = expectedFrequencies.GetValueOrDefaultNullable(item, null);
            if (freq == null)
            {
                expectedFrequencies.Put(item, 1);
            }
            else
            {
                expectedFrequencies.Put(item, freq.Value + 1);
            }
        }

        AssertEquals(expectedFrequencies, buffer.AsFrequencyMap());
    }

    public virtual void Test()
    {
        int iterations = AtLeast(100);
        for (int i = 0; i < iterations; ++i)
        {
            int maxSize = 2 + Random().NextInt(100);
            int numitems = Random().NextInt(5000);
            int maxitem = 1 + Random().NextInt(100);
            IList<int> items = new List<int>();
            int sentinel = Random().NextInt(200);
            FrequencyTrackingRingBuffer buffer = new FrequencyTrackingRingBuffer(maxSize, sentinel);
            for (int j = 0; j < numitems; ++j)
            {
                int item = Random().NextInt(maxitem);
                items.Add(item);
                buffer.Add(item);
            }

            AssertBuffer(buffer, maxSize, sentinel, items);
        }
    }

    public virtual void TestRamBytesUsed()
    {
        int maxSize = 2 + Random().NextInt(10000);
        int sentinel = Random().NextInt();
        FrequencyTrackingRingBuffer buffer = new FrequencyTrackingRingBuffer(maxSize, sentinel);
        for (int i = 0; i < 10000; ++i)
        {
            buffer.Add(Random().NextInt());
        }

        AssertEquals(RamUsageTester.RamUsed(buffer), buffer.RamBytesUsed());
    }
}