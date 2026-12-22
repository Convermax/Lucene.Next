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

namespace Lucene.Internal.Tests;
public class TestTestSecrets : LuceneTestCase
{
    public virtual void TestCallerOfGetter()
    {
        IllegalCallerException expected = ExpectThrows<IllegalCallerException>(typeof(IllegalCallerException), TestTestSecrets.IllegalCaller);
        AssertEquals("Lucene TestSecrets can only be used by the test-framework.", expected.GetMessage());
    }

    private static void IllegalCaller()
    {
        TestSecrets.GetIndexWriterAccess();
    }

    public virtual void TestCannotSet()
    {
        ExpectThrows(typeof(IllegalCallerException), (() => TestSecrets.SetIndexWriterAccess(null)));
        ExpectThrows(typeof(IllegalCallerException), (() => TestSecrets.SetConcurrentMergeSchedulerAccess(null)));
        ExpectThrows(typeof(IllegalCallerException), (() => TestSecrets.SetIndexPackageAccess(null)));
        ExpectThrows(typeof(IllegalCallerException), (() => TestSecrets.SetSegmentReaderAccess(null)));
        ExpectThrows(typeof(IllegalCallerException), (() => TestSecrets.SetFilterInputIndexAccess(null)));
    }
}