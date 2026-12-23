using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Tests.Index;
public class MockRandomMergePolicy : MergePolicy
{
    private readonly Random random;
    internal bool doNonBulkMerges = true;
    public MockRandomMergePolicy(Random random)
    {
        // fork a private random, since we are called
        // unpredictably from threads:
        this.random = new Random(random.NextInt());
    }

    /// <summary>
    /// Set to true if sometimes readers to be merged should be wrapped in a FilterReader to mixup bulk
    /// merging.
    /// </summary>
    public virtual void SetDoNonBulkMerges(bool v)
    {
        doNonBulkMerges = v;
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        Lucene.Index.MergePolicy.MergeSpecification mergeSpec = null;
        IList<SegmentCommitInfo> segments = new List<SegmentCommitInfo>();
        ISet<SegmentCommitInfo> merging = mergeContext.GetMergingSegments();
        foreach (SegmentCommitInfo sipc in segmentInfos)
        {
            if (!merging.Contains(sipc))
            {
                segments.Add(sipc);
            }
        }

        int numSegments = segments.Count;
        if (numSegments > 1 && (numSegments > 30 || random.NextInt(5) == 3))
        {
            Collections.Shuffle(segments, random);
            // TODO: sometimes make more than 1 merge?
            mergeSpec = new Lucene.Index.MergePolicy.MergeSpecification();
            int segsToMerge = TestUtil.NextInt(random, 1, numSegments);
            if (doNonBulkMerges && random.NextBoolean())
            {
                mergeSpec.Add(new MockRandomOneMerge(segments.SubList(0, segsToMerge), random.NextInt()));
            }
            else
            {
                mergeSpec.Add(new Lucene.Index.MergePolicy.OneMerge(segments.SubList(0, segsToMerge)));
            }
        }

        return mergeSpec;
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext)
    {
        IList<SegmentCommitInfo> eligibleSegments = new List<SegmentCommitInfo>();
        foreach (SegmentCommitInfo info in segmentInfos)
        {
            if (segmentsToMerge.ContainsKey(info))
            {
                eligibleSegments.Add(info);
            }
        }

        // System.out.println("MRMP: findMerges sis=" + segmentInfos + " eligible=" + eligibleSegments);
        Lucene.Index.MergePolicy.MergeSpecification mergeSpec = null;
        if (eligibleSegments.Count > 1 || (eligibleSegments.Count == 1 && IsMerged(segmentInfos, eligibleSegments[0], mergeContext) == false))
        {
            mergeSpec = new Lucene.Index.MergePolicy.MergeSpecification();
            // Already shuffled having come out of a set but
            // shuffle again for good measure:
            Collections.Shuffle(eligibleSegments, random);
            int upto = 0;
            while (upto < eligibleSegments.Count)
            {
                int max = Math.Min(10, eligibleSegments.Count - upto);
                int inc = max <= 2 ? max : TestUtil.NextInt(random, 2, max);
                if (doNonBulkMerges && random.NextBoolean())
                {
                    mergeSpec.Add(new MockRandomOneMerge(eligibleSegments.SubList(upto, upto + inc), random.NextInt()));
                }
                else
                {
                    mergeSpec.Add(new Lucene.Index.MergePolicy.OneMerge(eligibleSegments.SubList(upto, upto + inc)));
                }

                upto += inc;
            }
        }

        if (mergeSpec != null)
        {
            foreach (Lucene.Index.MergePolicy.OneMerge merge in mergeSpec.merges)
            {
                foreach (SegmentCommitInfo info in merge.segments)
                {
                    if (Asserts.Enabled && !(segmentsToMerge.ContainsKey(info)))
                        throw new InvalidOperationException("segmentsToMerge.ContainsKey(info)");
                }
            }
        }

        return mergeSpec;
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return FindMerges(null, segmentInfos, mergeContext);
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        Lucene.Index.MergePolicy.MergeSpecification mergeSpecification = FindMerges(null, segmentInfos, mergeContext);
        if (mergeSpecification == null)
        {
            return null;
        }

        // Do not return any merges involving already-merging segments.
        Lucene.Index.MergePolicy.MergeSpecification filteredMergeSpecification = new Lucene.Index.MergePolicy.MergeSpecification();
        foreach (Lucene.Index.MergePolicy.OneMerge oneMerge in mergeSpecification.merges)
        {
            bool filtered = false;
            IList<SegmentCommitInfo> nonMergingSegments = new List<SegmentCommitInfo>();
            foreach (SegmentCommitInfo sci in oneMerge.segments)
            {
                if (mergeContext.GetMergingSegments().Contains(sci) == false)
                {
                    nonMergingSegments.Add(sci);
                }
                else
                {
                    filtered = true;
                }
            }

            if (filtered == true)
            {
                if (nonMergingSegments.Count > 0)
                {
                    filteredMergeSpecification.Add(new Lucene.Index.MergePolicy.OneMerge(nonMergingSegments));
                }
            }
            else
            {
                filteredMergeSpecification.Add(oneMerge);
            }
        }

        if (filteredMergeSpecification.merges.Count > 0)
        {
            return filteredMergeSpecification;
        }

        return null;
    }

    internal class MockRandomOneMerge : Lucene.Index.MergePolicy.OneMerge
    {
        internal readonly Random r;
        internal MockRandomOneMerge(IList<SegmentCommitInfo> segments, int seed) : base(segments)
        {
            r = new Random(seed);
        }

        public override CodecReader WrapForMerge(CodecReader reader)
        {
            // wrap it (e.g. prevent bulk merge etc)
            // TODO: cut this over to FilterCodecReader api, we can explicitly
            // enable/disable bulk merge for portions of the index we want.
            int thingToDo = r.NextInt(7);
            if (thingToDo == 0)
            {
                // simple no-op FilterReader
                if (LuceneTestCase.VERBOSE)
                {
                    DummySystem.@out.Println("NOTE: MockRandomMergePolicy now swaps in a SlowCodecReaderWrapper for merging reader=" + reader);
                }

                return SlowCodecReaderWrapper.Wrap(new AnonymousFilterLeafReader(new MergeReaderWrapper(reader)));
            }
            else if (thingToDo == 1)
            {
                // renumber fields
                // NOTE: currently this only "blocks" bulk merges just by
                // being a FilterReader. But it might find bugs elsewhere,
                // and maybe the situation can be improved in the future.
                if (LuceneTestCase.VERBOSE)
                {
                    DummySystem.@out.Println("NOTE: MockRandomMergePolicy now swaps in a MismatchedLeafReader for merging reader=" + reader);
                }

                return new MismatchedCodecReader(reader, r);
            }
            else
            {
                // otherwise, reader is unchanged
                return reader;
            }
        }

        private sealed class AnonymousFilterLeafReader : FilterLeafReader
        {
            public AnonymousFilterLeafReader(LeafReader @in) : base(@in)
            {
            }

            public override CacheHelper GetCoreCacheHelper()
            {
                return @in.GetCoreCacheHelper();
            }

            public override CacheHelper GetReaderCacheHelper()
            {
                return @in.GetReaderCacheHelper();
            }
        }

        public override Lucene.Index.Sorter.DocMap Reorder(CodecReader reader, Lucene.Store.Directory dir, Executor executor)
        {
            if (r.NextBoolean())
            {
                if (LuceneTestCase.VERBOSE)
                {
                    DummySystem.@out.Println("NOTE: MockRandomMergePolicy now reverses reader=" + reader);
                }

                // Reverse the doc ID order
                return Reverse(reader);
            }

            if (executor != null && r.NextBoolean())
            {
                // submit random work to the executor
                Runnable dummyRunnable = (() =>
                {
                });
                FutureTask<DummyVoid> task = new FutureTask<DummyVoid>(dummyRunnable, null);
                executor.Execute(task.Run);
                try
                {
                    task.Get();
                }
                catch (System.Threading.ThreadInterruptedException e)
                {
                    throw new Lucene.Util.ThreadInterruptedException(e);
                }
                catch (ExecutionException e)
                {
                    throw IOUtils.RethrowAlways(e.GetCause());
                }
            }

            return null;
        }
    }

    internal static Lucene.Index.Sorter.DocMap Reverse(CodecReader reader)
    {
        int maxDoc = reader.MaxDoc();
        Lucene.Util.BitSet parents;
        if (reader.GetFieldInfos().GetParentField() == null)
        {
            parents = null;
        }
        else
        {
            parents = Lucene.Util.BitSet.Of(DocValues.GetNumeric(reader, reader.GetFieldInfos().GetParentField()), maxDoc);
        }

        return new AnonymousDocMap(maxDoc, parents);
    }

    private sealed class AnonymousDocMap : Lucene.Index.Sorter.DocMap
    {
        public override int Size()
        {
            return maxDoc;
        }

        public override int OldToNew(int docID)
        {
            if (parents == null)
            {
                return maxDoc - 1 - docID;
            }
            else
            {
                int oldBlockStart = docID == 0 ? 0 : parents.PrevSetBit(docID - 1) + 1;
                int oldBlockEnd = parents.NextSetBit(docID);
                int newBlockEnd = maxDoc - 1 - oldBlockStart;
                return newBlockEnd - (oldBlockEnd - docID);
            }
        }

        public override int NewToOld(int docID)
        {
            if (parents == null)
            {
                return maxDoc - 1 - docID;
            }
            else
            {
                int oldBlockEnd = parents.NextSetBit(maxDoc - 1 - docID);
                int newBlockEnd = OldToNew(oldBlockEnd);
                return oldBlockEnd - (newBlockEnd - docID);
            }
        }

        private readonly int maxDoc;
        private readonly Lucene.Util.BitSet parents;
        public AnonymousDocMap(int maxDoc, Lucene.Util.BitSet parents)
        {
            this.maxDoc = maxDoc;
            this.parents = parents;
        }
    }
}