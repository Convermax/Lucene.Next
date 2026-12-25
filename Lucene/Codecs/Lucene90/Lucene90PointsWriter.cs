using Lucene.Store;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Bkd;
using static Lucene.Index.PointValues;

namespace Lucene.Codecs.Lucene90;

/// <summary>
/// Writes dimensional values
/// </summary>
public class Lucene90PointsWriter : PointsWriter
{
    /// <summary>
    /// Outputs used to write the BKD tree data files.
    /// </summary>
    protected readonly IndexOutput metaOut, indexOut, dataOut;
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
        if (Asserts.Enabled && !writeState.FieldInfos.HasPointValues)
            throw new InvalidOperationException("writeState.fieldInfos.HasPointValues()");
        this.writeState = writeState;
        this.maxPointsInLeafNode = maxPointsInLeafNode;
        this.maxMBSortInHeap = maxMBSortInHeap;
        this.version = version;
        string dataFileName = IndexFileNames.SegmentFileName(writeState.SegmentInfo.Name, writeState.SegmentSuffix, Lucene90PointsFormat.DataExtension);
        dataOut = writeState.Directory.CreateOutput(dataFileName, writeState.Context);
        try
        {
            CodecUtil.WriteIndexHeader(dataOut, Lucene90PointsFormat.DataCodecName, Lucene90PointsFormat.VersionCurrent, writeState.SegmentInfo.Id, writeState.SegmentSuffix);
            string metaFileName = IndexFileNames.SegmentFileName(writeState.SegmentInfo.Name, writeState.SegmentSuffix, Lucene90PointsFormat.MetaExtension);
            metaOut = writeState.Directory.CreateOutput(metaFileName, writeState.Context);
            CodecUtil.WriteIndexHeader(metaOut, Lucene90PointsFormat.MetaCodecName, Lucene90PointsFormat.VersionCurrent, writeState.SegmentInfo.Id, writeState.SegmentSuffix);
            string indexFileName = IndexFileNames.SegmentFileName(writeState.SegmentInfo.Name, writeState.SegmentSuffix, Lucene90PointsFormat.IndexExtension);
            indexOut = writeState.Directory.CreateOutput(indexFileName, writeState.Context);
            CodecUtil.WriteIndexHeader(indexOut, Lucene90PointsFormat.IndexCodecName, Lucene90PointsFormat.VersionCurrent, writeState.SegmentInfo.Id, writeState.SegmentSuffix);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    public Lucene90PointsWriter(SegmentWriteState writeState, int maxPointsInLeafNode, double maxMBSortInHeap) : this(writeState, maxPointsInLeafNode, maxMBSortInHeap, Lucene90PointsFormat.VersionCurrent)
    {
    }

    /// <summary>
    /// Uses the defaults values for <c>maxPointsInLeafNode</c> (512) and <c>maxMBSortInHeap</c>
    /// (16.0)
    /// </summary>
    public Lucene90PointsWriter(SegmentWriteState writeState) : this(writeState, BKDConfig.DefaultMaxPointsInLeafNode, BKDWriter.DefaultMaxMbSortInHeap, Lucene90PointsFormat.VersionCurrent)
    {
    }

    /// <summary>
    /// Constructor that takes a version. This is used for testing with older versions.
    /// </summary>
    internal Lucene90PointsWriter(SegmentWriteState writeState, int version) : this(writeState, BKDConfig.DefaultMaxPointsInLeafNode, BKDWriter.DefaultMaxMbSortInHeap, version)
    {
    }

    public override void WriteField(FieldInfo fieldInfo, PointsReader reader)
    {
        PointValues.IPointTree values = reader.GetValues(fieldInfo.Name).GetPointTree();
        BKDConfig config = new BKDConfig(fieldInfo.PointDimensionCount, fieldInfo.PointIndexDimensionCount, fieldInfo.PointNumBytes, maxPointsInLeafNode);
        using (BKDWriter writer = new BKDWriter(writeState.SegmentInfo.MaxDoc, writeState.Directory, writeState.SegmentInfo.Name, config, maxMBSortInHeap, values.Count, Lucene90PointsFormat.BkdVersion(version)))
        {
            if (values is MutablePointTree mpt)
            {
                IORunnable runfinalizer = writer.WriteField(metaOut, indexOut, dataOut, fieldInfo.Name, mpt);
                if (runfinalizer != null)
                {
                    metaOut.WriteInt(fieldInfo.Number);
                    runfinalizer();
                }

                return;
            }

            values.VisitDocValues(new AnonymousIntersectVisitor(writer));
            // We could have 0 points on merge since all docs with dimensional fields may be deleted:
            IORunnable finalizer = writer.Finish(metaOut, indexOut, dataOut);
            if (finalizer != null)
            {
                metaOut.WriteInt(fieldInfo.Number);
                finalizer();
            }
        }
    }

    private sealed class AnonymousIntersectVisitor : PointValues.IntersectVisitor
    {
        private BKDWriter writer;

        public AnonymousIntersectVisitor(BKDWriter writer)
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
            return Relation.CellCrossesQuery;
        }
    }

    public override void Merge(MergeState mergeState)
    {
        /*
         * If indexSort is activated and some of the leaves are not sorted the next test will catch that
         * and the non-optimized merge will run. If the readers are all sorted then it's safe to perform
         * a bulk merge of the points.
         */
        foreach (PointsReader reader in mergeState.PointsReaders)
        {
            if (reader is Lucene90PointsReader == false)
            {
                // We can only bulk merge when all to-be-merged segments use our format:
                base.Merge(mergeState);
                return;
            }
        }

        foreach (PointsReader reader in mergeState.PointsReaders)
        {
            if (reader != null)
            {
                mergeState.CheckAborted();
                reader.CheckIntegrity(mergeState.OneMerge);
            }
        }

        foreach (FieldInfo fieldInfo in mergeState.MergeFieldInfos)
        {
            if (fieldInfo.PointDimensionCount != 0)
            {
                if (fieldInfo.PointDimensionCount == 1)
                {
                    // Worst case total maximum size (if none of the points are deleted):
                    long totMaxSize = 0;
                    for (int i = 0; i < mergeState.PointsReaders.Length; i++)
                    {
                        PointsReader reader = mergeState.PointsReaders[i];
                        if (reader != null)
                        {
                            FieldInfos readerFieldInfos = mergeState.FieldInfos[i];
                            FieldInfo readerFieldInfo = readerFieldInfos.GetFieldInfo(fieldInfo.Name);
                            if (readerFieldInfo != null && readerFieldInfo.PointDimensionCount > 0)
                            {
                                PointValues values = reader.GetValues(fieldInfo.Name);
                                if (values != null)
                                {
                                    totMaxSize += values.Count;
                                }
                            }
                        }
                    }

                    BKDConfig config = new BKDConfig(fieldInfo.PointDimensionCount, fieldInfo.PointIndexDimensionCount, fieldInfo.PointNumBytes, maxPointsInLeafNode);
                    // System.out.println("MERGE: field=" + fieldInfo.name);
                    // Optimize the 1D case to use BKDWriter.merge, which does a single merge sort of the
                    // already sorted incoming segments, instead of trying to sort all points again as if
                    // we were simply reindexing them:
                    using (BKDWriter writer = new BKDWriter(writeState.SegmentInfo.MaxDoc, writeState.Directory, writeState.SegmentInfo.Name, config, maxMBSortInHeap, totMaxSize, Lucene90PointsFormat.BkdVersion(version)))
                    {
                        IList<PointValues> pointValues = new List<PointValues>();
                        IList<MergeState.DocMap> docMaps = new List<MergeState.DocMap>();
                        for (int i = 0; i < mergeState.PointsReaders.Length; i++)
                        {
                            PointsReader reader = mergeState.PointsReaders[i];
                            if (reader != null)
                            {
                                // we confirmed this up above
                                if (Asserts.Enabled && !(reader is Lucene90PointsReader))
                                    throw new InvalidOperationException("readerisLucene90PointsReader");
                                Lucene90PointsReader reader90 = (Lucene90PointsReader)reader;
                                FieldInfos readerFieldInfos = mergeState.FieldInfos[i];
                                FieldInfo readerFieldInfo = readerFieldInfos.GetFieldInfo(fieldInfo.Name);
                                if (readerFieldInfo != null && readerFieldInfo.PointDimensionCount > 0)
                                {
                                    PointValues aPointValues = reader90.GetValues(readerFieldInfo.Name);
                                    if (aPointValues != null)
                                    {
                                        pointValues.Add(aPointValues);
                                        docMaps.Add(mergeState.DocMaps[i]);
                                    }
                                }
                            }
                        }

                        IORunnable finalizer = writer.Merge(metaOut, indexOut, dataOut, docMaps, pointValues);
                        if (finalizer != null)
                        {
                            metaOut.WriteInt(fieldInfo.Number);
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
        metaOut.WriteLong(indexOut.FilePointer);
        metaOut.WriteLong(dataOut.FilePointer);
        CodecUtil.WriteFooter(metaOut);
    }

    public override void Dispose()
    {
        IOUtils.Dispose(metaOut, indexOut, dataOut);
    }
}
