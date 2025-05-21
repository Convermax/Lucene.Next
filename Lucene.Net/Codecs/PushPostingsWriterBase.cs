using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Codecs;
public abstract class PushPostingsWriterBase : PostingsWriterBase
{
    // Reused in writeTerm
    private PostingsEnum postingsEnum;
    private int enumFlags;
    /// <summary>
    /// {@link FieldInfo} of current field being written.
    /// </summary>
    protected FieldInfo fieldInfo;
    /// <summary>
    /// {@link IndexOptions} of current field being written
    /// </summary>
    protected IndexOptions indexOptions;
    /// <summary>
    /// True if the current field writes freqs.
    /// </summary>
    protected bool writeFreqs;
    /// <summary>
    /// True if the current field writes positions.
    /// </summary>
    protected bool writePositions;
    /// <summary>
    /// True if the current field writes payloads.
    /// </summary>
    protected bool writePayloads;
    /// <summary>
    /// True if the current field writes offsets.
    /// </summary>
    protected bool writeOffsets;
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected PushPostingsWriterBase()
    {
    }

    /// <summary>
    /// Return a newly created empty TermState
    /// </summary>
    public abstract BlockTermState NewTermState();
    /// <summary>
    /// Start a new term. Note that a matching call to {@link #finishTerm(BlockTermState)} is done,
    /// only if the term has at least one document.
    /// </summary>
    public abstract void StartTerm(NumericDocValues norms);
    /// <summary>
    /// Finishes the current term. The provided {@link BlockTermState} contains the term's summary
    /// statistics, and will holds metadata from PBF when returned
    /// </summary>
    public abstract void FinishTerm(BlockTermState state);
    /// <summary>
    /// Sets the current field for writing, and returns the fixed length of long[] metadata (which is
    /// fixed per field), called when the writing switches to another field.
    /// </summary>
    public override void SetField(FieldInfo fieldInfo)
    {
        this.fieldInfo = fieldInfo;
        indexOptions = fieldInfo.GetIndexOptions();
        writeFreqs = indexOptions.CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0;
        writePositions = indexOptions.CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
        writeOffsets = indexOptions.CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
        writePayloads = fieldInfo.HasPayloads();
        if (writeFreqs == false)
        {
            enumFlags = 0;
        }
        else if (writePositions == false)
        {
            enumFlags = PostingsEnum.FREQS;
        }
        else if (writeOffsets == false)
        {
            if (writePayloads)
            {
                enumFlags = PostingsEnum.PAYLOADS;
            }
            else
            {
                enumFlags = PostingsEnum.POSITIONS;
            }
        }
        else
        {
            if (writePayloads)
            {
                enumFlags = PostingsEnum.PAYLOADS | PostingsEnum.OFFSETS;
            }
            else
            {
                enumFlags = PostingsEnum.OFFSETS;
            }
        }
    }

    public override BlockTermState WriteTerm(BytesRef term, Org.Apache.Lucene.Index.TermsEnum termsEnum, FixedBitSet docsSeen, NormsProducer norms)
    {
        NumericDocValues normValues;
        if (fieldInfo.HasNorms() == false)
        {
            normValues = null;
        }
        else
        {
            normValues = norms.GetNorms(fieldInfo);
        }

        StartTerm(normValues);
        postingsEnum = termsEnum.Postings(postingsEnum, enumFlags);
        if (!(postingsEnum != null))
            Debug.Fail("postingsEnum!=null");
        int docFreq = 0;
        long totalTermFreq = 0;
        while (true)
        {
            int docID = postingsEnum.NextDoc();
            if (docID == PostingsEnum.NO_MORE_DOCS)
            {
                break;
            }

            docFreq++;
            docsSeen.Set(docID);
            int freq;
            if (writeFreqs)
            {
                freq = postingsEnum.Freq();
                totalTermFreq += freq;
            }
            else
            {
                freq = -1;
            }

            StartDoc(docID, freq);
            if (writePositions)
            {
                for (int i = 0; i < freq; i++)
                {
                    int pos = postingsEnum.NextPosition();
                    BytesRef payload = writePayloads ? postingsEnum.GetPayload() : null;
                    int startOffset;
                    int endOffset;
                    if (writeOffsets)
                    {
                        startOffset = postingsEnum.StartOffset();
                        endOffset = postingsEnum.EndOffset();
                    }
                    else
                    {
                        startOffset = -1;
                        endOffset = -1;
                    }

                    AddPosition(pos, payload, startOffset, endOffset);
                }
            }

            FinishDoc();
        }

        if (docFreq == 0)
        {
            return null;
        }
        else
        {
            BlockTermState state = NewTermState();
            state.docFreq = docFreq;
            state.totalTermFreq = writeFreqs ? totalTermFreq : -1;
            FinishTerm(state);
            return state;
        }
    }

    /// <summary>
    /// Adds a new doc in this term. <code>freq</code> will be -1 when term frequencies are omitted for
    /// the field.
    /// </summary>
    public abstract void StartDoc(int docID, int freq);
    /// <summary>
    /// Add a new position and payload, and start/end offset. A null payload means no payload; a
    /// non-null payload with zero length also means no payload. Caller may reuse the {@link BytesRef}
    /// for the payload between calls (method must fully consume the payload). <code>startOffset</code>
    /// and <code>endOffset</code> will be -1 when offsets are not indexed.
    /// </summary>
    public abstract void AddPosition(int position, BytesRef payload, int startOffset, int endOffset);
    /// <summary>
    /// Called when we are done adding positions and payloads for each doc.
    /// </summary>
    public abstract void FinishDoc();
}