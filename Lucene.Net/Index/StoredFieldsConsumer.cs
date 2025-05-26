using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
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
internal class StoredFieldsConsumer
{
    internal readonly Codec codec;
    internal readonly Org.Apache.Lucene.Store.Directory directory;
    internal readonly Org.Apache.Lucene.Index.SegmentInfo info;
    internal StoredFieldsWriter writer;
    // this accountable either holds the writer or one that returns null.
    // it's cleaner than checking if the writer is null all over the place
    internal Accountable accountable = Accountable.NULL_ACCOUNTABLE;
    private int lastDoc;
    internal StoredFieldsConsumer(Codec codec, Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo info)
    {
        this.codec = codec;
        this.directory = directory;
        this.info = info;
        this.lastDoc = -1;
    }

    protected virtual void InitStoredFieldsWriter()
    {
        if (writer == null)
        {
            // TODO can we allocate this in the ctor? we call start document for every doc
            // anyway
            this.writer = codec.StoredFieldsFormat().FieldsWriter(directory, info, IOContext.DEFAULT);
            accountable = writer;
        }
    }

    internal virtual void StartDocument(int docID)
    {
        if (!(lastDoc < docID))
            Debug.Fail("lastDoc<docID");
        InitStoredFieldsWriter();
        while (++lastDoc < docID)
        {
            writer.StartDocument();
            writer.FinishDocument();
        }

        writer.StartDocument();
    }

    internal virtual void WriteField(FieldInfo info, StoredValue value)
    {
        switch (value.GetType())
        {
            case INTEGER:
                writer.WriteField(info, value.GetIntValue());
                break;
            case LONG:
                writer.WriteField(info, value.GetLongValue());
                break;
            case FLOAT:
                writer.WriteField(info, value.GetFloatValue());
                break;
            case DOUBLE:
                writer.WriteField(info, value.GetDoubleValue());
                break;
            case BINARY:
                writer.WriteField(info, value.GetBinaryValue());
                break;
            case STRING:
                writer.WriteField(info, value.GetStringValue());
                break;
            default:
                throw new InvalidOperationException();
                break;
        }
    }

    internal virtual void FinishDocument()
    {
        writer.FinishDocument();
    }

    internal virtual void Finish(int maxDoc)
    {
        while (lastDoc < maxDoc - 1)
        {
            StartDocument(lastDoc);
            FinishDocument();
            ++lastDoc;
        }
    }

    internal virtual void Flush(SegmentWriteState state, Org.Apache.Lucene.Index.Sorter.DocMap sortMap)
    {
        try
        {
            writer.Finish(state.segmentInfo.MaxDoc());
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
}