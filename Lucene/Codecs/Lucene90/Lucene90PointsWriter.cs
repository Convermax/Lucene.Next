using Lucene.Codecs;
using Lucene.Index;
using static Lucene.Index.PointValues;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Bkd;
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

namespace Lucene.Codecs.Lucene90;
public class Lucene90PointsWriter : PointsWriter
{
    /// <summary>
    /// Outputs used to write the BKD tree data files.
    /// </summary>
    protected readonly Lucene.Store.IndexOutput metaOut, indexOut, dataOut;
    internal readonly SegmentWriteState writeState;
    internal readonly int maxPointsInLeafNode;
    internal readonly double maxMBSortInHeap;
    internal readonly int version;
    private bool finished;
    /// <summary>
    /// Full constructor
    /// </summary>
    public Lucene90PointsWriter(SegmentWriteState writeState, int maxPointsInLeafNode, double maxMBSortInHeap, int version)
    {
        if (Asserts.Enabled && !(writeState.fieldInfos.HasPointValues()))
            throw new InvalidOperationException("writeState.fieldInfos.HasPointValues()");
        this.writeState = writeState;
        this.maxPointsInLeafNode = maxPointsInLeafNode;
        this.maxMBSortInHeap = maxMBSortInHeap;
        this.version = version;
        string dataFileName = IndexFileNames.SegmentFileName(writeState.segmentInfo.name, writeState.segmentSuffix, Lucene90PointsFormat.DATA_EXTENSION);
        dataOut = writeState.directory.CreateOutput(dataFileName, writeState.context);
        try
        {
            CodecUtil.WriteIndexHeader(dataOut, Lucene90PointsFormat.DATA_CODEC_NAME, Lucene90PointsFormat.VERSION_CURRENT, writeState.segmentInfo.GetId(), writeState.segmentSuffix);
            string metaFileName = IndexFileNames.SegmentFileName(writeState.segmentInfo.name, writeState.segmentSuffix, Lucene90PointsFormat.META_EXTENSION);
            metaOut = writeState.directory.CreateOutput(metaFileName, writeState.context);
            CodecUtil.WriteIndexHeader(metaOut, Lucene90PointsFormat.META_CODEC_NAME, Lucene90PointsFormat.VERSION_CURRENT, writeState.segmentInfo.GetId(), writeState.segmentSuffix);
            string indexFileName = IndexFileNames.SegmentFileName(writeState.segmentInfo.name, writeState.segmentSuffix, Lucene90PointsFormat.INDEX_EXTENSION);
            indexOut = writeState.directory.CreateOutput(indexFileName, writeState.context);
            CodecUtil.WriteIndexHeader(indexOut, Lucene90PointsFormat.INDEX_CODEC_NAME, Lucene90PointsFormat.VERSION_CURRENT, writeState.segmentInfo.GetId(), writeState.segmentSuffix);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    public Lucene90PointsWriter(SegmentWriteState writeState, int maxPointsInLeafNode, double maxMBSortInHeap) : this(writeState, maxPointsInLeafNode, maxMBSortInHeap, Lucene90PointsFormat.VERSION_CURRENT)
    {
    }

    /// <summary>
    /// Uses the defaults values for {@code maxPointsInLeafNode} (512) and {@code maxMBSortInHeap}
    /// (16.0)
    /// </summary>
    public Lucene90PointsWriter(SegmentWriteState writeState) : this(writeState, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE, BKDWriter.DEFAULT_MAX_MB_SORT_IN_HEAP, Lucene90PointsFormat.VERSION_CURRENT)
    {
    }

    /// <summary>
    /// Constructor that takes a version. This is used for testing with older versions.
    /// </summary>
    internal Lucene90PointsWriter(SegmentWriteState writeState, int version) : this(writeState, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE, BKDWriter.DEFAULT_MAX_MB_SORT_IN_HEAP, version)
    {
    }

    public override void WriteField(FieldInfo fieldInfo, PointsReader reader)
    {
        PointValues.PointTree values = reader.GetValues(fieldInfo.name).GetPointTree();
        BKDConfig config = new BKDConfig(fieldInfo.GetPointDimensionCount(), fieldInfo.GetPointIndexDimensionCount(), fieldInfo.GetPointNumBytes(), maxPointsInLeafNode);
        using (BKDWriter writer = new BKDWriter(writeState.segmentInfo.MaxDoc(), writeState.directory, writeState.segmentInfo.name, config, maxMBSortInHeap, values.Size(), Lucene90PointsFormat.BkdVersion(version)))
        {
            if (values is MutablePointTree mpt)
            {
                IORunnable runfinalizer = writer.WriteField(metaOut, indexOut, dataOut, fieldInfo.name, mpt);
                if (runfinalizer != null)
                {
                    metaOut.WriteInt(fieldInfo.number);
                    runfinalizer();
                }

                return;
            }

            values.VisitDocValues(new AnonymousLuceneIndexPointValuesIntersectVisitor(writer));
            // We could have 0 points on merge since all docs with dimensional fields may be deleted:
            IORunnable finalizer = writer.Finish(metaOut, indexOut, dataOut);
            if (finalizer != null)
            {
                metaOut.WriteInt(fieldInfo.number);
                finalizer();
            }
        }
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

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_CROSSES_QUERY;
        }
    }

    public override void Merge(MergeState mergeState)
    {
        /*
         * If indexSort is activated and some of the leaves are not sorted the next test will catch that
         * and the non-optimized merge will run. If the readers are all sorted then it's safe to perform
         * a bulk merge of the points.
         */
        foreach (PointsReader reader in mergeState.pointsReaders)
        {
            if (reader is Lucene90PointsReader == false)
            {
                // We can only bulk merge when all to-be-merged segments use our format:
                base.Merge(mergeState);
                return;
            }
        }

        foreach (PointsReader reader in mergeState.pointsReaders)
        {
            if (reader != null)
            {
                mergeState.CheckAborted();
                reader.CheckIntegrity(mergeState.oneMerge);
            }
        }

        foreach (FieldInfo fieldInfo in mergeState.mergeFieldInfos)
        {
            if (fieldInfo.GetPointDimensionCount() != 0)
            {
                if (fieldInfo.GetPointDimensionCount() == 1)
                {
                    // Worst case total maximum size (if none of the points are deleted):
                    long totMaxSize = 0;
                    for (int i = 0; i < mergeState.pointsReaders.Length; i++)
                    {
                        PointsReader reader = mergeState.pointsReaders[i];
                        if (reader != null)
                        {
                            FieldInfos readerFieldInfos = mergeState.fieldInfos[i];
                            FieldInfo readerFieldInfo = readerFieldInfos.FieldInfo(fieldInfo.name);
                            if (readerFieldInfo != null && readerFieldInfo.GetPointDimensionCount() > 0)
                            {
                                PointValues values = reader.GetValues(fieldInfo.name);
                                if (values != null)
                                {
                                    totMaxSize += values.Size();
                                }
                            }
                        }
                    }

                    BKDConfig config = new BKDConfig(fieldInfo.GetPointDimensionCount(), fieldInfo.GetPointIndexDimensionCount(), fieldInfo.GetPointNumBytes(), maxPointsInLeafNode);
                    // System.out.println("MERGE: field=" + fieldInfo.name);
                    // Optimize the 1D case to use BKDWriter.merge, which does a single merge sort of the
                    // already sorted incoming segments, instead of trying to sort all points again as if
                    // we were simply reindexing them:
                    using (BKDWriter writer = new BKDWriter(writeState.segmentInfo.MaxDoc(), writeState.directory, writeState.segmentInfo.name, config, maxMBSortInHeap, totMaxSize, Lucene90PointsFormat.BkdVersion(version)))
                    {
                        IList<PointValues> pointValues = new List<PointValues>();
                        IList<MergeState.DocMap> docMaps = new List<MergeState.DocMap>();
                        for (int i = 0; i < mergeState.pointsReaders.Length; i++)
                        {
                            PointsReader reader = mergeState.pointsReaders[i];
                            if (reader != null)
                            {
                                // we confirmed this up above
                                if (Asserts.Enabled && !(reader is Lucene90PointsReader))
                                    throw new InvalidOperationException("readerisLucene90PointsReader");
                                Lucene90PointsReader reader90 = (Lucene90PointsReader)(reader);
                                FieldInfos readerFieldInfos = mergeState.fieldInfos[i];
                                FieldInfo readerFieldInfo = readerFieldInfos.FieldInfo(fieldInfo.name);
                                if (readerFieldInfo != null && readerFieldInfo.GetPointDimensionCount() > 0)
                                {
                                    PointValues aPointValues = reader90.GetValues(readerFieldInfo.name);
                                    if (aPointValues != null)
                                    {
                                        pointValues.Add(aPointValues);
                                        docMaps.Add(mergeState.docMaps[i]);
                                    }
                                }
                            }
                        }

                        IORunnable finalizer = writer.Merge(metaOut, indexOut, dataOut, docMaps, pointValues);
                        if (finalizer != null)
                        {
                            metaOut.WriteInt(fieldInfo.number);
                            finalizer();
                        }
                    }
                }
                else
                {
                    MergeOneField(mergeState, fieldInfo);
                }
            }
        }

        Finish();
    }

    public override void Finish()
    {
        if (finished)
        {
            throw new InvalidOperationException("already finished");
        }

        finished = true;
        metaOut.WriteInt(-1);
        CodecUtil.WriteFooter(indexOut);
        CodecUtil.WriteFooter(dataOut);
        metaOut.WriteLong(indexOut.GetFilePointer());
        metaOut.WriteLong(dataOut.GetFilePointer());
        CodecUtil.WriteFooter(metaOut);
    }

    public override void Dispose()
    {
        IOUtils.Dispose(metaOut, indexOut, dataOut);
    }
}
