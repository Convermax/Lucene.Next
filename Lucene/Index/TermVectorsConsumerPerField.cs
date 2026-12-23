using Lucene.Analysis.Tokenattributes;
using Lucene.Codecs;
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
internal sealed class TermVectorsConsumerPerField : TermsHashPerField
{
    private TermVectorsPostingsArray termVectorsPostingsArray;
    private readonly TermVectorsConsumer termsWriter;
    private readonly FieldInvertState fieldState;
    private readonly FieldInfo fieldInfo;
    private bool doVectors;
    private bool doVectorPositions;
    private bool doVectorOffsets;
    private bool doVectorPayloads;
    private OffsetAttribute offsetAttribute;
    private PayloadAttribute payloadAttribute;
    private TermFrequencyAttribute termFreqAtt;
    private readonly BytesRefBlockPool termBytePool;
    // if enabled, and we actually saw any for this field
    private bool hasPayloads;
    internal TermVectorsConsumerPerField(FieldInvertState invertState, TermVectorsConsumer termsHash, FieldInfo fieldInfo) : base(2, termsHash.intPool, termsHash.bytePool, termsHash.termBytePool, termsHash.bytesUsed, null, fieldInfo.name, fieldInfo.GetIndexOptions())
    {
        this.termsWriter = termsHash;
        this.fieldInfo = fieldInfo;
        this.fieldState = invertState;
        termBytePool = new BytesRefBlockPool(termsHash.termBytePool);
    }

    /// <summary>
    /// Called once per field per document if term vectors are enabled, to write the vectors to
    /// RAMOutputStream, which is then quickly flushed to the real term vectors files in the Directory.
    /// </summary>
    internal override void Finish()
    {
        if (!doVectors || GetNumTerms() == 0)
        {
            return;
        }

        termsWriter.AddFieldToFlush(this);
    }

    internal void FinishDocument()
    {
        if (doVectors == false)
        {
            return;
        }

        doVectors = false;
        int numPostings = GetNumTerms();
        BytesRef flushTerm = termsWriter.flushTerm;
        if (Asserts.Enabled && !(numPostings >= 0))
            throw new InvalidOperationException("numPostings>=0");
        TermVectorsPostingsArray postings = termVectorsPostingsArray;
        TermVectorsWriter tv = termsWriter.writer;
        SortTerms();
        int[] termIDs = GetSortedTermIDs();
        tv.StartField(fieldInfo, numPostings, doVectorPositions, doVectorOffsets, hasPayloads);
        ByteSliceReader posReader = doVectorPositions ? termsWriter.vectorSliceReaderPos : null;
        ByteSliceReader offReader = doVectorOffsets ? termsWriter.vectorSliceReaderOff : null;
        for (int j = 0; j < numPostings; j++)
        {
            int termID = termIDs[j];
            int freq = postings.freqs[termID];
            // Get BytesRef
            termBytePool.FillBytesRef(flushTerm, postings.textStarts[termID]);
            tv.StartTerm(flushTerm, freq);
            if (doVectorPositions || doVectorOffsets)
            {
                if (posReader != null)
                {
                    InitReader(posReader, termID, 0);
                }

                if (offReader != null)
                {
                    InitReader(offReader, termID, 1);
                }

                tv.AddProx(freq, posReader, offReader);
            }

            tv.FinishTerm();
        }

        tv.FinishField();
        Reset();
        fieldInfo.SetStoreTermVectors();
    }

    internal override bool Start(IndexableField field, bool first)
    {
        base.Start(field, first);
        termFreqAtt = fieldState.termFreqAttribute;
        if (Asserts.Enabled && !(field.FieldType().IndexOptions != IndexOptions.NONE))
            throw new InvalidOperationException("field.FieldType().IndexOptions()!=IndexOptions.NONE");
        if (first)
        {
            if (GetNumTerms() != 0)
            {
                // Only necessary if previous doc hit a
                // non-aborting exception while writing vectors in
                // this field:
                Reset();
            }

            ReinitHash();
            hasPayloads = false;
            doVectors = field.FieldType().StoreTermVectors;
            if (doVectors)
            {
                doVectorPositions = field.FieldType().StoreTermVectorPositions;
                // Somewhat confusingly, unlike postings, you are
                // allowed to index TV offsets without TV positions:
                doVectorOffsets = field.FieldType().StoreTermVectorOffsets();
                if (doVectorPositions)
                {
                    doVectorPayloads = field.FieldType().StoreTermVectorPayloads();
                }
                else
                {
                    doVectorPayloads = false;
                    if (field.FieldType().StoreTermVectorPayloads())
                    {
                        // TODO: move this check somewhere else, and impl the other missing ones
                        throw new ArgumentException("cannot index term vector payloads without term vector positions (field=\"" + field.Name() + "\")");
                    }
                }
            }
            else
            {
                if (field.FieldType().StoreTermVectorOffsets())
                {
                    throw new ArgumentException("cannot index term vector offsets when term vectors are not indexed (field=\"" + field.Name() + "\")");
                }

                if (field.FieldType().StoreTermVectorPositions)
                {
                    throw new ArgumentException("cannot index term vector positions when term vectors are not indexed (field=\"" + field.Name() + "\")");
                }

                if (field.FieldType().StoreTermVectorPayloads())
                {
                    throw new ArgumentException("cannot index term vector payloads when term vectors are not indexed (field=\"" + field.Name() + "\")");
                }
            }
        }
        else
        {
            if (doVectors != field.FieldType().StoreTermVectors)
            {
                throw new ArgumentException("all instances of a given field name must have the same term vectors settings (storeTermVectors changed for field=\"" + field.Name() + "\")");
            }

            if (doVectorPositions != field.FieldType().StoreTermVectorPositions)
            {
                throw new ArgumentException("all instances of a given field name must have the same term vectors settings (storeTermVectorPositions changed for field=\"" + field.Name() + "\")");
            }

            if (doVectorOffsets != field.FieldType().StoreTermVectorOffsets())
            {
                throw new ArgumentException("all instances of a given field name must have the same term vectors settings (storeTermVectorOffsets changed for field=\"" + field.Name() + "\")");
            }

            if (doVectorPayloads != field.FieldType().StoreTermVectorPayloads())
            {
                throw new ArgumentException("all instances of a given field name must have the same term vectors settings (storeTermVectorPayloads changed for field=\"" + field.Name() + "\")");
            }
        }

        if (doVectors)
        {
            if (doVectorOffsets)
            {
                offsetAttribute = fieldState.offsetAttribute;
                if (Asserts.Enabled && !(offsetAttribute != null))
                    throw new InvalidOperationException("offsetAttribute!=null");
            }

            if (doVectorPayloads)
            {
                // Can be null:
                payloadAttribute = fieldState.payloadAttribute;
            }
            else
            {
                payloadAttribute = null;
            }
        }

        return doVectors;
    }

    internal void WriteProx(TermVectorsPostingsArray postings, int termID)
    {
        if (doVectorOffsets)
        {
            int startOffset = fieldState.offset + offsetAttribute.StartOffset();
            int endOffset = fieldState.offset + offsetAttribute.EndOffset();
            WriteVInt(1, startOffset - postings.lastOffsets[termID]);
            WriteVInt(1, endOffset - startOffset);
            postings.lastOffsets[termID] = endOffset;
        }

        if (doVectorPositions)
        {
            BytesRef payload;
            if (payloadAttribute == null)
            {
                payload = null;
            }
            else
            {
                payload = payloadAttribute.GetPayload();
            }

            int pos = fieldState.position - postings.lastPositions[termID];
            if (payload != null && payload.length > 0)
            {
                WriteVInt(0, (pos << 1) | 1);
                WriteVInt(0, payload.length);
                WriteBytes(0, payload.bytes, payload.offset, payload.length);
                hasPayloads = true;
            }
            else
            {
                WriteVInt(0, pos << 1);
            }

            postings.lastPositions[termID] = fieldState.position;
        }
    }

    internal override void NewTerm(int termID, int docID)
    {
        TermVectorsPostingsArray postings = termVectorsPostingsArray;
        postings.freqs[termID] = GetTermFreq();
        postings.lastOffsets[termID] = 0;
        postings.lastPositions[termID] = 0;
        WriteProx(postings, termID);
    }

    internal override void AddTerm(int termID, int docID)
    {
        TermVectorsPostingsArray postings = termVectorsPostingsArray;
        postings.freqs[termID] += GetTermFreq();
        WriteProx(postings, termID);
    }

    private int GetTermFreq()
    {
        if (termFreqAtt == null)
        {
            return 1;
        }

        int freq = termFreqAtt.GetTermFrequency();
        if (freq != 1)
        {
            if (doVectorPositions)
            {
                throw new ArgumentException("field \"" + GetFieldName() + "\": cannot index term vector positions while using custom TermFrequencyAttribute");
            }

            if (doVectorOffsets)
            {
                throw new ArgumentException("field \"" + GetFieldName() + "\": cannot index term vector offsets while using custom TermFrequencyAttribute");
            }
        }

        return freq;
    }

    internal override void NewPostingsArray()
    {
        termVectorsPostingsArray = (TermVectorsPostingsArray)(postingsArray);
    }

    internal override ParallelPostingsArray CreatePostingsArray(int size)
    {
        return new TermVectorsPostingsArray(size);
    }

    internal sealed class TermVectorsPostingsArray : ParallelPostingsArray
    {
        internal TermVectorsPostingsArray(int size) : base(size)
        {
            freqs = new int[size];
            lastOffsets = new int[size];
            lastPositions = new int[size];
        }

        // How many times this term occurred in the current doc
        internal int[] freqs;
        // Last offset we saw
        internal int[] lastOffsets;
        // Last position where this term occurred
        internal int[] lastPositions;
        internal override ParallelPostingsArray NewInstance(int size)
        {
            return new TermVectorsPostingsArray(size);
        }

        internal override void CopyTo(ParallelPostingsArray toArray, int numToCopy)
        {
            if (Asserts.Enabled && !(toArray is TermVectorsPostingsArray))
                throw new InvalidOperationException("toArrayisTermVectorsPostingsArray");
            TermVectorsPostingsArray to = (TermVectorsPostingsArray)(toArray);
            base.CopyTo(toArray, numToCopy);
            Array.Copy(freqs, 0, to.freqs, 0, size);
            Array.Copy(lastOffsets, 0, to.lastOffsets, 0, size);
            Array.Copy(lastPositions, 0, to.lastPositions, 0, size);
        }

        internal override int BytesPerPosting()
        {
            return base.BytesPerPosting() + 3 * sizeof(int);
        }
    }
}