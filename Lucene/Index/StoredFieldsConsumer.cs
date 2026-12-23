using Lucene.Codecs;
using Lucene.Document;
using Lucene.Store;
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

namespace Lucene.Index;
internal class StoredFieldsConsumer
{
    internal readonly Codec codec;
    internal readonly Lucene.Store.Directory directory;
    internal readonly Lucene.Index.SegmentInfo info;
    internal StoredFieldsWriter writer;
    // this accountable either holds the writer or one that returns null.
    // it's cleaner than checking if the writer is null all over the place
    internal Accountable accountable = Accountable.NULL_ACCOUNTABLE;
    private int lastDoc;
    internal StoredFieldsConsumer(Codec codec, Lucene.Store.Directory directory, Lucene.Index.SegmentInfo info)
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
        if (Asserts.Enabled && !(lastDoc < docID))
            throw new InvalidOperationException("lastDoc<docID");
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
            case StoredValue.Type.INTEGER:
                writer.WriteField(info, value.GetIntValue());
                break;
            case StoredValue.Type.LONG:
                writer.WriteField(info, value.GetLongValue());
                break;
            case StoredValue.Type.FLOAT:
                writer.WriteField(info, value.GetFloatValue());
                break;
            case StoredValue.Type.DOUBLE:
                writer.WriteField(info, value.GetDoubleValue());
                break;
            case StoredValue.Type.BINARY:
                writer.WriteField(info, value.GetBinaryValue());
                break;
            case StoredValue.Type.DATA_INPUT:
                writer.WriteField(info, value.GetDataInputValue());
                break;
            case StoredValue.Type.STRING:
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
            StartDocument(lastDoc + 1);
            FinishDocument();
        }
    }

    internal virtual void Flush(SegmentWriteState state, Lucene.Index.Sorter.DocMap sortMap)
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