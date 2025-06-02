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

namespace Lucene.Index;
public class TestNoMergeScheduler : LuceneTestCase
{
    [Test]
    public virtual void TestNoMergeScheduler()
    {
        MergeScheduler ms = NoMergeScheduler.INSTANCE;
        ms.Dispose();
        ms.Merge(null, RandomPicks.RandomFrom(Random(), MergeTrigger.Values()));
    }

    [Test]
    public virtual void TestFinalSingleton()
    {
        AssertTrue(Modifier.IsFinal(typeof(NoMergeScheduler).GetModifiers()));
        Constructor<object>[] ctors = typeof(NoMergeScheduler).GetDeclaredConstructors();
        AssertEquals("expected 1 private ctor only: " + DummyArrays.ToString(ctors), 1, ctors.Length);
        AssertTrue("that 1 should be private: " + ctors[0], Modifier.IsPrivate(ctors[0].GetModifiers()));
    }

    [Test]
    public virtual void TestMethodsOverridden()
    {
        // Ensures that all methods of MergeScheduler are overridden. That's
        // important to ensure that NoMergeScheduler overrides everything, so that
        // no unexpected behavior/error occurs
        foreach (Method m in typeof(NoMergeScheduler).GetMethods())
        {
            // getDeclaredMethods() returns just those methods that are declared on
            // NoMergeScheduler. getMethods() returns those that are visible in that
            // context, including ones from Object. So just filter out Object. If in
            // the future MergeScheduler will extend a different class than Object,
            // this will need to change.
            if (m.GetDeclaringClass() != typeof(object))
            {
                AssertTrue(m + " is not overridden !", m.GetDeclaringClass() == typeof(NoMergeScheduler));
            }
        }
    }
}