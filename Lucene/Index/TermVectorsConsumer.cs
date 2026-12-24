using Lucene.Codecs;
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
internal class TermVectorsConsumer : TermsHash
{
    protected readonly Lucene.Store.Directory directory;
    protected readonly Lucene.Index.SegmentInfo info;
    protected readonly Codec codec;
    internal TermVectorsWriter writer;
    /// <summary>
    /// Scratch term used by TermVectorsConsumerPerField.finishDocument.
    /// </summary>
    internal readonly BytesRef flushTerm = new BytesRef();
    /// <summary>
    /// Used by TermVectorsConsumerPerField when serializing the term vectors.
    /// </summary>
    internal readonly ByteSliceReader vectorSliceReaderPos = new ByteSliceReader();
    internal readonly ByteSliceReader vectorSliceReaderOff = new ByteSliceReader();
    private bool hasVectors;
    private int numVectorFields;
    internal int lastDocID;
    private TermVectorsConsumerPerField[] perFields = new TermVectorsConsumerPerField[1];
    // this accountable either holds the writer or one that returns null.
    // it's cleaner than checking if the writer is null all over the place
    internal Accountable accountable = Accountable.NULL_ACCOUNTABLE;
    internal TermVectorsConsumer(IntBlockPool.Allocator intBlockAllocator, ByteBlockPool.Allocator byteBlockAllocator, Lucene.Store.Directory directory, Lucene.Index.SegmentInfo info, Codec codec) : base(intBlockAllocator, byteBlockAllocator, Counter.NewCounter(), null)
    {
        this.directory = directory;
        this.info = info;
        this.codec = codec;
    }

    internal override void Flush(Dictionary<string, TermsHashPerField> fieldsToFlush, SegmentWriteState state, Lucene.Index.Sorter.DocMap sortMap, NormsProducer norms)
    {
        if (writer != null)
        {
            int numDocs = state.segmentInfo.MaxDoc();
            if (Asserts.Enabled && !(numDocs > 0))
                throw new InvalidOperationException("numDocs>0");
            // At least one doc in this run had term vectors enabled
            try
            {
                Fill(numDocs);
                if (Asserts.Enabled && !(state.segmentInfo != null))
                    throw new InvalidOperationException("state.segmentInfo!=null");
                writer.Finish(numDocs);
            }
            finally
            {
                IOUtils.Dispose(writer);
            }
        }
    }

    /// <summary>
    /// Fills in no-term-vectors for all docs we haven't seen since the last doc that had term vectors.
    /// </summary>
    internal virtual void Fill(int docID)
    {
        while (lastDocID < docID)
        {
            writer.StartDocument(0);
            writer.FinishDocument();
            lastDocID++;
        }
    }

    internal virtual void InitTermVectorsWriter()
    {
        if (writer == null)
        {
            Lucene.Store.IOContext context = IOContext.Flush(new FlushInfo(lastDocID, bytesUsed.Get()));
            writer = codec.TermVectorsFormat().VectorsWriter(directory, info, context);
            lastDocID = 0;
            accountable = writer;
        }
    }

    internal virtual void SetHasVectors()
    {
        hasVectors = true;
    }

    internal override void FinishDocument(int docID)
    {
        if (!hasVectors)
        {
            return;
        }

        // Fields in term vectors are UTF16 sorted:
        ArrayUtil.IntroSort(perFields, 0, numVectorFields);
        InitTermVectorsWriter();
        Fill(docID);
        // Append term vectors to the real outputs:
        writer.StartDocument(numVectorFields);
        for (int i = 0; i < numVectorFields; i++)
        {
            perFields[i].FinishDocument();
        }

        writer.FinishDocument();
        if (Asserts.Enabled && !(lastDocID == docID))
            throw new InvalidOperationException("lastDocID=" + lastDocID + " docID=" + docID);
        lastDocID++;
        // Java drops all blocks after every document. Here that takes a tenth of the time of indexing, because new ones are cleared first.
        intPool.Reset(false, true);
        bytePool.Reset(true, true);
        ResetFields();
    }

    public override void Abort()
    {
        try
        {
            base.Abort();
        }
        finally
        {
            IOUtils.CloseWhileHandlingException(writer);
            Reset();
        }
    }

    internal virtual void ResetFields()
    {
        // don't hang onto stuff from previous doc
        DummyArrays.Fill(perFields, null);
        numVectorFields = 0;
    }

    internal override TermsHashPerField AddField(FieldInvertState invertState, FieldInfo fieldInfo)
    {
        return new TermVectorsConsumerPerField(invertState, this, fieldInfo);
    }

    internal virtual void AddFieldToFlush(TermVectorsConsumerPerField fieldToFlush)
    {
        if (numVectorFields == perFields.Length)
        {
            int newSize = ArrayUtil.Oversize(numVectorFields + 1, RamUsageEstimator.NUM_BYTES_OBJECT_REF);
            TermVectorsConsumerPerField[] newArray = new TermVectorsConsumerPerField[newSize];
            Array.Copy(perFields, 0, newArray, 0, numVectorFields);
            perFields = newArray;
        }

        perFields[numVectorFields++] = fieldToFlush;
    }

    internal override void StartDocument()
    {
        ResetFields();
        numVectorFields = 0;
    }
}