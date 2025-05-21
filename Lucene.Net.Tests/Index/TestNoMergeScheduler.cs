using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Index;
public class TestNoMergeScheduler : LuceneTestCase
{
    public virtual void TestNoMergeScheduler()
    {
        MergeScheduler ms = NoMergeScheduler.INSTANCE;
        ms.Dispose();
        ms.Merge(null, RandomPicks.RandomFrom(Random(), MergeTrigger.Values()));
    }

    public virtual void TestFinalSingleton()
    {
        AssertTrue(Modifier.IsFinal(typeof(NoMergeScheduler).GetModifiers()));
        Constructor<object>[] ctors = typeof(NoMergeScheduler).GetDeclaredConstructors();
        AssertEquals("expected 1 private ctor only: " + DummyArrays.ToString(ctors), 1, ctors.Length);
        AssertTrue("that 1 should be private: " + ctors[0], Modifier.IsPrivate(ctors[0].GetModifiers()));
    }

    public virtual void TestMethodsOverridden()
    {
        // no unexpected behavior/error occurs
        foreach (Method m in typeof(NoMergeScheduler).GetMethods())
        {
            // this will need to change.
            if (m.GetDeclaringClass() != typeof(object))
            {
                AssertTrue(m + " is not overridden !", m.GetDeclaringClass() == typeof(NoMergeScheduler));
            }
        }
    }
}