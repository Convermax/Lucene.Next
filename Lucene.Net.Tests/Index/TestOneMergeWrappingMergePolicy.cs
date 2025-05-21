using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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
public class TestOneMergeWrappingMergePolicy : LuceneTestCase
{
    private class PredeterminedMergePolicy : MergePolicy
    {
        private readonly MergePolicy.MergeSpecification merges;
        private readonly MergePolicy.MergeSpecification forcedMerges;
        private readonly MergePolicy.MergeSpecification forcedDeletesMerges;
        public PredeterminedMergePolicy(MergePolicy.MergeSpecification merges, MergePolicy.MergeSpecification forcedMerges, MergePolicy.MergeSpecification forcedDeletesMerges)
        {
            this.merges = merges;
            this.forcedMerges = forcedMerges;
            this.forcedDeletesMerges = forcedDeletesMerges;
        }

        public override MergePolicy.MergeSpecification FindMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
        {
            return merges;
        }

        public override MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, Dictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext)
        {
            return forcedMerges;
        }

        public override MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, MergeContext mergeContext)
        {
            return forcedDeletesMerges;
        }
    }

    private class WrappedOneMerge : MergePolicy.OneMerge
    {
        internal readonly MergePolicy.OneMerge original;
        public WrappedOneMerge(MergePolicy.OneMerge original) : base(original.segments)
        {
            this.original = original;
        }
    }

    public virtual void TestSegmentsAreWrapped()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            // first create random merge specs
            MergePolicy.MergeSpecification msM = CreateRandomMergeSpecification(dir);
            MergePolicy.MergeSpecification msF = CreateRandomMergeSpecification(dir);
            MergePolicy.MergeSpecification msD = CreateRandomMergeSpecification(dir);
            // secondly, pass them to the predetermined merge policy constructor
            MergePolicy originalMP = new PredeterminedMergePolicy(msM, msF, msD);
            // thirdly wrap the predetermined merge policy
            MergePolicy oneMergeWrappingMP = new OneMergeWrappingMergePolicy(originalMP, ((merge) => new WrappedOneMerge(merge)));
            // finally, ask for merges and check what we got
            ImplTestSegmentsAreWrapped(msM, oneMergeWrappingMP.FindMerges(null, null, null));
            ImplTestSegmentsAreWrapped(msF, oneMergeWrappingMP.FindForcedMerges(null, 0, null, null));
            ImplTestSegmentsAreWrapped(msD, oneMergeWrappingMP.FindForcedDeletesMerges(null, null));
        }
    }

    private static void ImplTestSegmentsAreWrapped(MergePolicy.MergeSpecification originalMS, MergePolicy.MergeSpecification testMS)
    {
        // wrapping does not add or remove merge specs
        AssertEquals((originalMS == null), (testMS == null));
        if (originalMS == null)
            return;
        AssertEquals(originalMS.merges.Count, testMS.merges.Count);
        // wrapping does not re-order merge specs
        for (int ii = 0; ii < originalMS.merges.Count; ++ii)
        {
            MergePolicy.OneMerge originalOM = originalMS.merges[ii];
            MergePolicy.OneMerge testOM = testMS.merges[ii];
            // wrapping wraps
            AssertTrue(testOM is WrappedOneMerge);
            WrappedOneMerge wrappedOM = (WrappedOneMerge)(testOM);
            // and what is wrapped is what was originally passed in
            AssertEquals(originalOM, wrappedOM.original);
        }
    }

    private static MergePolicy.MergeSpecification CreateRandomMergeSpecification(Org.Apache.Lucene.Store.Directory dir)
    {
        MergePolicy.MergeSpecification ms;
        if (0 < Random().NextInt(10))
        {
            // ~ 1 in 10 times return null
            ms = new MergePolicy.MergeSpecification();
            // append up to 10 (random non-sensical) one merge objects
            for (int ii = 0; ii < Random().NextInt(10); ++ii)
            {
                Org.Apache.Lucene.Index.SegmentInfo si = new Org.Apache.Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, TestUtil.RandomSimpleString(Random()), Random().NextInt(), Random().NextBoolean(), false, null, Collections.EmptyMap(), TestUtil.RandomSimpleString(Random(), StringHelper.ID_LENGTH, StringHelper.ID_LENGTH).GetBytes(StandardCharsets.US_ASCII), Collections.EmptyMap(), null);
                IList<SegmentCommitInfo> segments = new LinkedList<SegmentCommitInfo>();
                segments.Add(new SegmentCommitInfo(si, 0, 0, 0, 0, 0, StringHelper.RandomId()));
                ms.Add(new MergePolicy.OneMerge(segments));
            }
        }

        return null;
    }
}