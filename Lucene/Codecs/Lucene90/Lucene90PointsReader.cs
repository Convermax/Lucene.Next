using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Bkd;

namespace Lucene.Codecs.Lucene90;

/// <summary>
/// Reads point values previously written with <see cref="Lucene90PointsWriter"/>
/// </summary>
public class Lucene90PointsReader : PointsReader
{
    internal readonly IndexInput indexIn, dataIn;
    internal readonly SegmentReadState readState;
    internal readonly IntObjectHashMap<PointValues> readers = new IntObjectHashMap<PointValues>();
    /// <summary>
    /// Sole constructor
    /// </summary>
    public Lucene90PointsReader(SegmentReadState readState)
    {
        this.readState = readState;
        string metaFileName = IndexFileNames.SegmentFileName(readState.segmentInfo.name, readState.segmentSuffix, Lucene90PointsFormat.META_EXTENSION);
        string indexFileName = IndexFileNames.SegmentFileName(readState.segmentInfo.name, readState.segmentSuffix, Lucene90PointsFormat.INDEX_EXTENSION);
        string dataFileName = IndexFileNames.SegmentFileName(readState.segmentInfo.name, readState.segmentSuffix, Lucene90PointsFormat.DATA_EXTENSION);
        try
        {
            indexIn = readState.directory.OpenInput(indexFileName, readState.context.WithHints(FileTypeHint.INDEX));
            CodecUtil.CheckIndexHeader(indexIn, Lucene90PointsFormat.INDEX_CODEC_NAME, Lucene90PointsFormat.VERSION_START, Lucene90PointsFormat.VERSION_CURRENT, readState.segmentInfo.GetId(), readState.segmentSuffix);
            CodecUtil.RetrieveChecksum(indexIn);
            // Points read whole ranges of bytes at once, so pass ReadAdvice.NORMAL to perform readahead.
            // DATA
            dataIn = readState.directory.OpenInput(dataFileName, readState.context.WithHints(FileTypeHint.DATA));
            CodecUtil.CheckIndexHeader(dataIn, Lucene90PointsFormat.DATA_CODEC_NAME, Lucene90PointsFormat.VERSION_START, Lucene90PointsFormat.VERSION_CURRENT, readState.segmentInfo.GetId(), readState.segmentSuffix);
            CodecUtil.RetrieveChecksum(dataIn);
            long indexLength = -1, dataLength = -1;
            using (ChecksumIndexInput metaIn = readState.directory.OpenChecksumInput(metaFileName))
            {
                Exception priorE = null;
                try
                {
                    CodecUtil.CheckIndexHeader(metaIn, Lucene90PointsFormat.META_CODEC_NAME, Lucene90PointsFormat.VERSION_START, Lucene90PointsFormat.VERSION_CURRENT, readState.segmentInfo.GetId(), readState.segmentSuffix);
                    while (true)
                    {
                        int fieldNumber = metaIn.ReadInt();
                        if (fieldNumber == -1)
                        {
                            break;
                        }
                        else if (fieldNumber < 0)
                        {
                            throw new CorruptIndexException("Illegal field number: " + fieldNumber, metaIn);
                        }

                        PointValues reader = new BKDReader(metaIn, indexIn, dataIn);
                        readers.Put(fieldNumber, reader);
                    }

                    indexLength = metaIn.ReadLong();
                    dataLength = metaIn.ReadLong();
                }
                catch (Exception t)
                {
                    priorE = t;
                }
                finally
                {
                    CodecUtil.CheckFooter(metaIn, priorE);
                }
            }

            // At this point, checksums of the meta file have been validated so we
            // know that indexLength and dataLength are very likely correct.
            CodecUtil.RetrieveChecksum(indexIn, indexLength);
            CodecUtil.RetrieveChecksum(dataIn, dataLength);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    /// <summary>
    /// Returns the underlying <see cref="BKDReader"/>.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public override PointValues GetValues(string fieldName)
    {
        FieldInfo fieldInfo = readState.fieldInfos.FieldInfo(fieldName);
        if (fieldInfo == null)
        {
            throw new ArgumentException("field=\"" + fieldName + "\" is unrecognized");
        }

        if (fieldInfo.GetPointDimensionCount() == 0)
        {
            throw new ArgumentException("field=\"" + fieldName + "\" did not index point values");
        }

        return readers[fieldInfo.number];
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        CodecUtil.ChecksumEntireFile(indexIn, merge);
        CodecUtil.ChecksumEntireFile(dataIn, merge);
    }

    public override void Dispose()
    {
        IOUtils.Dispose(indexIn, dataIn);
        // Free up heap:
        readers.Clear();
    }
}
