using static Org.Apache.Lucene.Codecs.Lucene90.Lucene90NormsFormat;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Codecs.Lucene90;
internal sealed class Lucene90NormsConsumer : NormsConsumer
{
    internal Org.Apache.Lucene.Store.IndexOutput data, meta;
    internal readonly int maxDoc;
    internal Lucene90NormsConsumer(SegmentWriteState state, string dataCodec, string dataExtension, string metaCodec, string metaExtension)
    {
        bool success = false;
        try
        {
            string dataName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, dataExtension);
            data = state.directory.CreateOutput(dataName, state.context);
            CodecUtil.WriteIndexHeader(data, dataCodec, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            string metaName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, metaExtension);
            meta = state.directory.CreateOutput(metaName, state.context);
            CodecUtil.WriteIndexHeader(meta, metaCodec, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            maxDoc = state.segmentInfo.MaxDoc();
            success = true;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(this);
            }
        }
    }

    public override void Dispose()
    {
        bool success = false;
        try
        {
            if (meta != null)
            {
                // write EOF marker
                meta.WriteInt(-1);
                // write checksum
                CodecUtil.WriteFooter(meta);
            }

            if (data != null)
            {
                // write checksum
                CodecUtil.WriteFooter(data);
            }

            success = true;
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(data, meta);
            }
            else
            {
                IOUtils.CloseWhileHandlingException(data, meta);
            }

            meta = data = null;
        }
    }

    public override void AddNormsField(FieldInfo field, NormsProducer normsProducer)
    {
        NumericDocValues values = normsProducer.GetNorms(field);
        int numDocsWithValue = 0;
        long min = long.MaxValue;
        long max = long.MinValue;
        for (int doc = values.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = values.NextDoc())
        {
            numDocsWithValue++;
            long v = values.LongValue();
            min = Math.Min(min, v);
            max = Math.Max(max, v);
        }

        if (!(numDocsWithValue <= maxDoc))
            Debug.Fail("numDocsWithValue<=maxDoc");
        meta.WriteInt(field.number);
        if (numDocsWithValue == 0)
        {
            // docsWithFieldOffset
            meta.WriteLong(-2);
            // docsWithFieldLength
            meta.WriteLong(0L);
            // jumpTableEntryCount
            meta.WriteShort((short)(-1));
            // denseRankPower
            meta.WriteByte((byte)(-1));
        }
        else if (numDocsWithValue == maxDoc)
        {
            // docsWithFieldOffset
            meta.WriteLong(-1);
            // docsWithFieldLength
            meta.WriteLong(0L);
            // jumpTableEntryCount
            meta.WriteShort((short)(-1));
            // denseRankPower
            meta.WriteByte((byte)(-1));
        }
        else
        {
            long offset = data.GetFilePointer();
            // docsWithFieldOffset
            meta.WriteLong(offset);
            values = normsProducer.GetNorms(field);
            short jumpTableEntryCount = IndexedDISI.WriteBitSet(values, data, IndexedDISI.DEFAULT_DENSE_RANK_POWER);
            // docsWithFieldLength
            meta.WriteLong(data.GetFilePointer() - offset);
            meta.WriteShort(jumpTableEntryCount);
            meta.WriteByte(IndexedDISI.DEFAULT_DENSE_RANK_POWER);
        }

        meta.WriteInt(numDocsWithValue);
        int numBytesPerValue = NumBytesPerValue(min, max);
        meta.WriteByte((byte)(numBytesPerValue));
        if (numBytesPerValue == 0)
        {
            meta.WriteLong(min);
        }
        else
        {
            // normsOffset
            meta.WriteLong(data.GetFilePointer());
            values = normsProducer.GetNorms(field);
            WriteValues(values, numBytesPerValue, data);
        }
    }

    private int NumBytesPerValue(long min, long max)
    {
        if (min >= max)
        {
            return 0;
        }
        else if (min >= byte.MinValue && max <= byte.MaxValue)
        {
            return 1;
        }
        else if (min >= short.MinValue && max <= short.MaxValue)
        {
            return 2;
        }
        else if (min >= int.MinValue && max <= int.MaxValue)
        {
            return 4;
        }
        else
        {
            return 8;
        }
    }

    private void WriteValues(NumericDocValues values, int numBytesPerValue, Org.Apache.Lucene.Store.IndexOutput @out)
    {
        for (int doc = values.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = values.NextDoc())
        {
            long value = values.LongValue();
            switch (numBytesPerValue)
            {
                case 1:
                    @out.WriteByte((byte)(value));
                    break;
                case 2:
                    @out.WriteShort((short)(value));
                    break;
                case 4:
                    @out.WriteInt((int)(value));
                    break;
                case 8:
                    @out.WriteLong(value);
                    break;
                default:
                    throw new InvalidOperationException();
                    break;
            }
        }
    }
}