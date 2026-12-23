using Lucene.Codecs;
using Lucene.Codecs.Blocktreeords;
using Lucene.Codecs.Lucene104;
using Lucene.Codecs.Lucene90;
using Lucene.Codecs.Lucene99;
using Lucene.Codecs.Memory;
using Lucene.Index;
using static Lucene.Index.PointValues;
using Lucene.Store;
using Lucene.Tests.Codecs.Asserting;
using Lucene.Tests.Codecs.Blockterms;
using Lucene.Tests.Codecs.Bloom;
using Lucene.Tests.Codecs.Mockrandom;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Bkd;
using Lucene.Util.Quantization;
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
public class RandomCodec : AssertingCodec
{
    /// <summary>
    /// Shuffled list of postings formats to use for new mappings
    /// </summary>
    private IList<PostingsFormat> formats = new List<PostingsFormat>();
    /// <summary>
    /// Shuffled list of docvalues formats to use for new mappings
    /// </summary>
    private IList<DocValuesFormat> dvFormats = new List<DocValuesFormat>();
    /// <summary>
    /// Shuffled list of knn formats to use for new mappings
    /// </summary>
    private IList<KnnVectorsFormat> knnFormats = new List<KnnVectorsFormat>();
    /// <summary>
    /// unique set of format names this codec knows about
    /// </summary>
    public HashSet<string> formatNames = new HashSet<string>();
    /// <summary>
    /// unique set of docvalues format names this codec knows about
    /// </summary>
    public HashSet<string> dvFormatNames = new HashSet<string>();
    /// <summary>
    /// unique set of knn format names this codec knows about
    /// </summary>
    public HashSet<string> knnFormatNames = new HashSet<string>();
    public readonly HashSet<string> avoidCodecs;
    /// <summary>
    /// memorized field to postingsformat mappings
    /// </summary>
     // note: we have to sync this map even though it's just for debugging/toString,
    // otherwise DWPT's .toString() calls that iterate over the map can
    // cause concurrentmodificationexception if indexwriter's infostream is on
    private IDictionary<string, PostingsFormat> previousMappings = Collections.SynchronizedMap(new Dictionary<string, PostingsFormat>());
    private IDictionary<string, DocValuesFormat> previousDVMappings = Collections.SynchronizedMap(new Dictionary<string, DocValuesFormat>());
    private IDictionary<string, KnnVectorsFormat> previousKnnMappings = Collections.SynchronizedMap(new Dictionary<string, KnnVectorsFormat>());
    private readonly int perFieldSeed;
    // a little messy: randomize the default codec's parameters here.
    // with the default values, we have e,g, 512 points in leaf nodes,
    // which is less effective for testing.
    // TODO: improve how we randomize this...
    private readonly int maxPointsInLeafNode;
    private readonly double maxMBSortInHeap;
    private readonly int bkdSplitRandomSeed;
    public override PointsFormat PointsFormat()
    {
        return new AssertingPointsFormat(new AnonymousPointsFormat(maxPointsInLeafNode, maxMBSortInHeap, this));
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor : Lucene.Index.PointValues.IntersectVisitor
    {
        private BKDWriter writer;

        public AnonymousLuceneIndexPointValuesIntersectVisitor(BKDWriter writer)
        {
            this.writer = writer;
        }

        public override void Visit(int docID)
        {
            throw new InvalidOperationException();
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            writer.Add(packedValue, docID);
        }

        public override PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return PointValues.Relation.CELL_CROSSES_QUERY;
        }
    }

    private sealed class AnonymousLucene90PointsWriter : Lucene90PointsWriter
    {
        public override void WriteField(FieldInfo fieldInfo, PointsReader reader)
        {
            PointValues.PointTree values = reader.GetValues(fieldInfo.name).GetPointTree();
            BKDConfig config = new BKDConfig(fieldInfo.GetPointDimensionCount(), fieldInfo.GetPointIndexDimensionCount(), fieldInfo.GetPointNumBytes(), maxPointsInLeafNode);
            using (BKDWriter writer = new RandomlySplittingBKDWriter(writeState.segmentInfo.MaxDoc(), writeState.directory, writeState.segmentInfo.name, config, maxMBSortInHeap, values.Size(), this.pclass.bkdSplitRandomSeed ^ TestUtil.StableHashCode(fieldInfo.name)))
            {
                values.VisitDocValues(new AnonymousLuceneIndexPointValuesIntersectVisitor(writer));
                // We could have 0 points on merge since all docs with dimensional fields may be
                // deleted:
                IORunnable finalizer = writer.Finish(metaOut, indexOut, dataOut);
                if (finalizer != null)
                {
                    metaOut.WriteInt(fieldInfo.number);
                    finalizer();
                }
            }
        }

        private readonly Lucene.Index.SegmentWriteState writeState;
        private readonly int maxPointsInLeafNode;
        private readonly double maxMBSortInHeap;
        private readonly RandomCodec pclass;
        public AnonymousLucene90PointsWriter(Lucene.Index.SegmentWriteState writeState, int maxPointsInLeafNode, double maxMBSortInHeap, RandomCodec pclass) : base(writeState, maxPointsInLeafNode, maxMBSortInHeap)
        {
            this.writeState = writeState;
            this.maxPointsInLeafNode = maxPointsInLeafNode;
            this.maxMBSortInHeap = maxMBSortInHeap;
            this.pclass = pclass;
        }
    }

    private sealed class AnonymousPointsFormat : PointsFormat
    {
        private int maxPointsInLeafNode;
        private double maxMBSortInHeap;
        private RandomCodec pclass;

        public AnonymousPointsFormat(int maxPointsInLeafNode, double maxMBSortInHeap, RandomCodec pclass)
        {
            this.maxPointsInLeafNode = maxPointsInLeafNode;
            this.maxMBSortInHeap = maxMBSortInHeap;
            this.pclass = pclass;
        }

        public override PointsWriter FieldsWriter(SegmentWriteState writeState)
        {
            return new AnonymousLucene90PointsWriter(writeState, maxPointsInLeafNode, maxMBSortInHeap, pclass);
        }

        public override PointsReader FieldsReader(SegmentReadState readState)
        {
            return new Lucene90PointsReader(readState);
        }
    }

    public override PostingsFormat GetPostingsFormatForField(string name)
    {
        if (!previousMappings.TryGetValue(name, out PostingsFormat? codec))
        {
            codec = formats[Math.Abs(perFieldSeed ^ TestUtil.StableHashCode(name)) % formats.Count];
            previousMappings.Put(name, codec);
            // Safety:
            if (Asserts.Enabled && !(previousMappings.Count < 10000))
                throw new InvalidOperationException("test went insane");
        }

        return codec;
    }

    public override DocValuesFormat GetDocValuesFormatForField(string name)
    {
        if (!previousDVMappings.TryGetValue(name, out DocValuesFormat? codec))
        {
            codec = dvFormats[Math.Abs(perFieldSeed ^ TestUtil.StableHashCode(name)) % dvFormats.Count];
            previousDVMappings.Put(name, codec);
            // Safety:
            if (Asserts.Enabled && !(previousDVMappings.Count < 10000))
                throw new InvalidOperationException("test went insane");
        }

        return codec;
    }

    public override KnnVectorsFormat GetKnnVectorsFormatForField(string name)
    {
        if (!previousKnnMappings.TryGetValue(name, out KnnVectorsFormat? format))
        {
            format = knnFormats[Math.Abs(perFieldSeed ^ TestUtil.StableHashCode(name)) % knnFormats.Count];
            previousKnnMappings.Put(name, format);
            // Safety:
            if (Asserts.Enabled && !(previousKnnMappings.Count < 10000))
                throw new InvalidOperationException("test went insane");
        }

        return format;
    }

    public RandomCodec(Random random, HashSet<string> avoidCodecs)
    {
        this.perFieldSeed = random.NextInt();
        this.avoidCodecs = avoidCodecs;
        // TODO: make it possible to specify min/max terms per
        // block via CL:
        int minItemsPerBlock = TestUtil.NextInt(random, 2, 100);
        int maxItemsPerBlock = 2 * (Math.Max(2, minItemsPerBlock - 1)) + random.NextInt(100);
        int lowFreqCutoff = TestUtil.NextInt(random, 2, 100);
        maxPointsInLeafNode = TestUtil.NextInt(random, 16, 2048);
        maxMBSortInHeap = 5.0 + (3 * random.NextDouble());
        bkdSplitRandomSeed = random.NextInt();
        Add(avoidCodecs, TestUtil.GetDefaultPostingsFormat(minItemsPerBlock, maxItemsPerBlock), new FSTPostingsFormat(), new DirectPostingsFormat(LuceneTestCase.Rarely(random) ? 1 : (LuceneTestCase.Rarely(random) ? int.MaxValue : maxItemsPerBlock), LuceneTestCase.Rarely(random) ? 1 : (LuceneTestCase.Rarely(random) ? int.MaxValue : lowFreqCutoff)), new TestBloomFilteredLucenePostings(), new MockRandomPostingsFormat(random), new BlockTreeOrdsPostingsFormat(minItemsPerBlock, maxItemsPerBlock), new LuceneFixedGap(TestUtil.NextInt(random, 1, 1000)), new LuceneVarGapFixedInterval(TestUtil.NextInt(random, 1, 1000)), new LuceneVarGapDocFreqInterval(TestUtil.NextInt(random, 1, 100), TestUtil.NextInt(random, 1, 1000)), TestUtil.GetDefaultPostingsFormat(), new AssertingPostingsFormat());
        AddDocValues(avoidCodecs, TestUtil.GetDefaultDocValuesFormat(), new Lucene90DocValuesFormat(), new AssertingDocValuesFormat());
        bool concurrentKnnMerging = random.NextBoolean();
        AddKnn(avoidCodecs, TestUtil.GetDefaultKnnVectorsFormat(), new Lucene99HnswVectorsFormat(TestUtil.NextInt(random, 5, 50), TestUtil.NextInt(random, 10, 50), concurrentKnnMerging ? TestUtil.NextInt(random, 2, 8) : 1, concurrentKnnMerging ? ForkJoinPool.CommonPool() : null, 0), new Lucene104HnswScalarQuantizedVectorsFormat(QuantizedByteVectorValues.ScalarEncoding.SEVEN_BIT, TestUtil.NextInt(random, 5, 50), TestUtil.NextInt(random, 10, 50), concurrentKnnMerging ? TestUtil.NextInt(random, 2, 8) : 1, concurrentKnnMerging ? ForkJoinPool.CommonPool() : null, 0), new Lucene104HnswScalarQuantizedVectorsFormat(QuantizedByteVectorValues.ScalarEncoding.UNSIGNED_BYTE, TestUtil.NextInt(random, 5, 50), TestUtil.NextInt(random, 10, 50), concurrentKnnMerging ? TestUtil.NextInt(random, 2, 8) : 1, concurrentKnnMerging ? ForkJoinPool.CommonPool() : null, 0), new Lucene104HnswScalarQuantizedVectorsFormat(QuantizedByteVectorValues.ScalarEncoding.PACKED_NIBBLE, TestUtil.NextInt(random, 5, 50), TestUtil.NextInt(random, 10, 50), concurrentKnnMerging ? TestUtil.NextInt(random, 2, 8) : 1, concurrentKnnMerging ? ForkJoinPool.CommonPool() : null, 0), new AssertingKnnVectorsFormat());
        Collections.Shuffle(formats, random);
        Collections.Shuffle(dvFormats, random);
        Collections.Shuffle(knnFormats, random);
        // Avoid too many open files:
        if (formats.Count > 4)
        {
            formats = formats.SubList(0, 4);
        }

        if (dvFormats.Count > 4)
        {
            dvFormats = dvFormats.SubList(0, 4);
        }

        if (knnFormats.Count > 4)
        {
            knnFormats = knnFormats.SubList(0, 4);
        }
    }

    public RandomCodec(Random random) : this(random, new HashSet<string>())
    {
    }

    private void Add(ISet<string> avoidCodecs, params PostingsFormat[] postings)
    {
        foreach (PostingsFormat p in postings)
        {
            if (!avoidCodecs.Contains(p.GetName()))
            {
                formats.Add(p);
                formatNames.Add(p.GetName());
            }
        }
    }

    private void AddDocValues(ISet<string> avoidCodecs, params DocValuesFormat[] docvalues)
    {
        foreach (DocValuesFormat d in docvalues)
        {
            if (!avoidCodecs.Contains(d.GetName()))
            {
                dvFormats.Add(d);
                dvFormatNames.Add(d.GetName());
            }
        }
    }

    private void AddKnn(HashSet<string> avoidCodecs, params KnnVectorsFormat[] knnFormat)
    {
        foreach (KnnVectorsFormat kf in knnFormat)
        {
            if (!avoidCodecs.Contains(kf.GetName()))
            {
                knnFormats.Add(kf);
                knnFormatNames.Add(kf.GetName());
            }
        }
    }

    public override string ToString()
    {
        return base.ToString() + ": " + previousMappings.ToString() + ", knn_vectors:" + previousKnnMappings.ToString() + ", docValues:" + previousDVMappings.ToString() + ", maxPointsInLeafNode=" + maxPointsInLeafNode + ", maxMBSortInHeap=" + maxMBSortInHeap;
    }

    /// <summary>
    /// Just like {@link BKDWriter} except it evilly picks random ways to split cells on recursion to
    /// try to provoke geo APIs that get upset at fun rectangles.
    /// </summary>
    private class RandomlySplittingBKDWriter : BKDWriter
    {
        internal readonly Random random;
        public RandomlySplittingBKDWriter(int maxDoc, Lucene.Store.Directory tempDir, string tempFileNamePrefix, BKDConfig config, double maxMBSortInHeap, long totalPointCount, int randomSeed) : base(maxDoc, tempDir, tempFileNamePrefix, config, maxMBSortInHeap, totalPointCount)
        {
            this.random = new Random(randomSeed);
        }

        protected override int Split(byte[] minPackedValue, byte[] maxPackedValue, int[] parentDims)
        {
            // BKD normally defaults by the widest dimension, to try to make as squarish cells as
            // possible, but we just pick a random one ;)
            return random.NextInt(config.numIndexDims);
        }
    }
}