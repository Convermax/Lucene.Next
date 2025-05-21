using Org.Apache.Lucene.Codecs;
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

namespace Org.Apache.Lucene.Index;
internal class VectorValuesConsumer
{
    private readonly Codec codec;
    private readonly Org.Apache.Lucene.Store.Directory directory;
    private readonly Org.Apache.Lucene.Index.SegmentInfo segmentInfo;
    private readonly InfoStream infoStream;
    private Accountable accountable = Accountable.NULL_ACCOUNTABLE;
    private KnnVectorsWriter writer;
    internal VectorValuesConsumer(Codec codec, Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo segmentInfo, InfoStream infoStream)
    {
        this.codec = codec;
        this.directory = directory;
        this.segmentInfo = segmentInfo;
        this.infoStream = infoStream;
    }

    private void InitKnnVectorsWriter(string fieldName)
    {
        if (writer == null)
        {
            KnnVectorsFormat fmt = codec.KnnVectorsFormat();
            if (fmt == null)
            {
                throw new InvalidOperationException("field=\"" + fieldName + "\" was indexed as vectors but codec does not support vectors");
            }

            SegmentWriteState initialWriteState = new SegmentWriteState(infoStream, directory, segmentInfo, null, null, IOContext.DEFAULT);
            writer = fmt.FieldsWriter(initialWriteState);
            accountable = writer;
        }
    }

    public virtual KnnFieldVectorsWriter<object> AddField(FieldInfo fieldInfo)
    {
        InitKnnVectorsWriter(fieldInfo.name);
        return writer.AddField(fieldInfo);
    }

    internal virtual void Flush(SegmentWriteState state, Org.Apache.Lucene.Index.Sorter.DocMap sortMap)
    {
        if (writer == null)
            return;
        try
        {
            writer.Flush(state.segmentInfo.MaxDoc(), sortMap);
            writer.Finish();
        }
        finally
        {
            IOUtils.Dispose(writer);
        }
    }

    internal virtual void Abort()
    {
        IOUtils.CloseWhileHandlingException(writer);
    }

    public virtual Accountable GetAccountable()
    {
        return accountable;
    }
}