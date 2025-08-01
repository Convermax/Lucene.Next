using Lucene.Misc;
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

namespace Lucene.Misc.Util;
public class TestCollectorMemoryTracker : LuceneTestCase
{
    public virtual void TestAdditionsAndDeletions()
    {
        // 100 Bytes
        long perCollectorMemoryLimit = 100;
        CollectorMemoryTracker collectorMemoryTracker = new CollectorMemoryTracker("testMemoryTracker", perCollectorMemoryLimit);
        collectorMemoryTracker.UpdateBytes(50);
        AssertEquals(collectorMemoryTracker.GetBytes(), 50);
        collectorMemoryTracker.UpdateBytes(-30);
        AssertEquals(collectorMemoryTracker.GetBytes(), 20);
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            collectorMemoryTracker.UpdateBytes(130);
        }));
        collectorMemoryTracker.UpdateBytes(-110);
        AssertEquals(collectorMemoryTracker.GetBytes(), 40);
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            collectorMemoryTracker.UpdateBytes(-90);
        }));
    }
}