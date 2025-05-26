using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Internal.Hppc;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Bkd;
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

namespace Org.Apache.Lucene.Codecs.Lucene90;
public class Lucene90PointsReader : PointsReader
{
    private readonly IndexInput indexIn, dataIn;
    private readonly SegmentReadState readState;
    private readonly IntObjectHashMap<PointValues> readers = new IntObjectHashMap();
    /// <summary>
    /// Sole constructor
    /// </summary>
    public Lucene90PointsReader(SegmentReadState readState)
    {
        this.readState = readState;
        string metaFileName = IndexFileNames.SegmentFileName(readState.segmentInfo.name, readState.segmentSuffix, Lucene90PointsFormat.META_EXTENSION);
        string indexFileName = IndexFileNames.SegmentFileName(readState.segmentInfo.name, readState.segmentSuffix, Lucene90PointsFormat.INDEX_EXTENSION);
        string dataFileName = IndexFileNames.SegmentFileName(readState.segmentInfo.name, readState.segmentSuffix, Lucene90PointsFormat.DATA_EXTENSION);
        bool success = false;
        try
        {
            indexIn = readState.directory.OpenInput(indexFileName, readState.context.WithReadAdvice(ReadAdvice.RANDOM_PRELOAD));
            CodecUtil.CheckIndexHeader(indexIn, Lucene90PointsFormat.INDEX_CODEC_NAME, Lucene90PointsFormat.VERSION_START, Lucene90PointsFormat.VERSION_CURRENT, readState.segmentInfo.GetId(), readState.segmentSuffix);
            CodecUtil.RetrieveChecksum(indexIn);
            // Points read whole ranges of bytes at once, so pass ReadAdvice.NORMAL to perform readahead.
            dataIn = readState.directory.OpenInput(dataFileName, readState.context.WithReadAdvice(ReadAdvice.NORMAL));
            CodecUtil.CheckIndexHeader(dataIn, Lucene90PointsFormat.DATA_CODEC_NAME, Lucene90PointsFormat.VERSION_START, Lucene90PointsFormat.VERSION_CURRENT, readState.segmentInfo.GetId(), readState.segmentSuffix);
            CodecUtil.RetrieveChecksum(dataIn);
            long indexLength = -1, dataLength = -1;
            using (Org.Apache.Lucene.Store.ChecksumIndexInput metaIn = readState.directory.OpenChecksumInput(metaFileName))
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
                            throw new Org.Apache.Lucene.Index.CorruptIndexException("Illegal field number: " + fieldNumber, metaIn);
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
            success = true;
        }
        finally
        {
            if (success == false)
            {
                IOUtils.CloseWhileHandlingException(this);
            }
        }
    }

    /// <summary>
    /// Returns the underlying {@link BKDReader}.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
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

    public override void CheckIntegrity()
    {
        CodecUtil.ChecksumEntireFile(indexIn);
        CodecUtil.ChecksumEntireFile(dataIn);
    }

    public override void Dispose()
    {
        IOUtils.Dispose(indexIn, dataIn);
        // Free up heap:
        readers.Clear();
    }
}