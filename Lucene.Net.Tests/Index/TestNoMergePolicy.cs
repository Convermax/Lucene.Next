using static Org.Apache.Lucene.Index.MergePolicy;
using Org.Apache.Lucene.Tests.Index;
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
public class TestNoMergePolicy : BaseMergePolicyTestCase
{
    public override MergePolicy MergePolicy()
    {
        return NoMergePolicy.INSTANCE;
    }

    public virtual void TestNoMergePolicy()
    {
        MergePolicy mp = MergePolicy();
        AssertNull(mp.FindMerges(null, (SegmentInfos)(null), null));
        AssertNull(mp.FindForcedMerges(null, 0, null, null));
        AssertNull(mp.FindForcedDeletesMerges(null, null));
    }

    public virtual void TestFinalSingleton()
    {
        AssertTrue(Modifier.IsFinal(typeof(NoMergePolicy).GetModifiers()));
        Constructor<object>[] ctors = typeof(NoMergePolicy).GetDeclaredConstructors();
        AssertEquals("expected 1 private ctor only: " + DummyArrays.ToString(ctors), 1, ctors.Length);
        AssertTrue("that 1 should be private: " + ctors[0], Modifier.IsPrivate(ctors[0].GetModifiers()));
    }

    public virtual void TestMethodsOverridden()
    {
        // Ensures that all methods of MergePolicy are overridden. That's important
        // to ensure that NoMergePolicy overrides everything, so that no unexpected
        // behavior/error occurs
        foreach (Method m in typeof(NoMergePolicy).GetMethods())
        {
            // getDeclaredMethods() returns just those methods that are declared on
            // NoMergePolicy. getMethods() returns those that are visible in that
            // context, including ones from Object. So just filter out Object. If in
            // the future MergePolicy will extend a different class than Object, this
            // will need to change.
            if (m.GetName().Equals("clone"))
            {
                continue;
            }

            if (m.GetDeclaringClass() != typeof(object) && !Modifier.IsFinal(m.GetModifiers()))
            {
                AssertTrue(m + " is not overridden ! ", m.GetDeclaringClass() == typeof(NoMergePolicy));
            }
        }
    }

    protected override void AssertSegmentInfos(MergePolicy policy, SegmentInfos infos)
    {
        foreach (SegmentCommitInfo info in infos)
        {
            AssertEquals(IndexWriter.SOURCE_FLUSH, info.info.GetAttribute(IndexWriter.SOURCE));
        }
    }

    protected override void AssertMerge(MergePolicy policy, Org.Apache.Lucene.Index.MergePolicy.MergeSpecification merge)
    {
        // should never happen
        Fail();
    }

    public override void TestSimulateAppendOnly()
    {
        // Reduce numbers as this merge policy doesn't work well with lots of data
        DoTestSimulateAppendOnly(MergePolicy(), 1000000, 10000);
    }

    public override void TestSimulateUpdates()
    {
        // Reduce numbers as this merge policy doesn't work well with lots of data
        DoTestSimulateUpdates(MergePolicy(), 100000, 1000);
    }
}