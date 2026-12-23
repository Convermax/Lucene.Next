using Lucene.Analysis.Tokenattributes;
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
internal sealed class FreqProxTermsWriterPerField : TermsHashPerField
{
    private Lucene.Index.FreqProxTermsWriterPerField.FreqProxPostingsArray freqProxPostingsArray;
    private readonly FieldInvertState fieldState;
    private readonly FieldInfo fieldInfo;
    internal readonly bool hasFreq;
    internal readonly bool hasProx;
    internal readonly bool hasOffsets;
    internal readonly bool isTermDoc;
    internal PayloadAttribute payloadAttribute;
    internal OffsetAttribute offsetAttribute;
    internal TermFrequencyAttribute termFreqAtt;
    /// <summary>
    /// Set to true if any token had a payload in the current segment.
    /// </summary>
    internal bool sawPayloads;
    internal FreqProxTermsWriterPerField(FieldInvertState invertState, TermsHash termsHash, FieldInfo fieldInfo, TermsHashPerField nextPerField) : base(fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) ? 2 : 1, termsHash.intPool, termsHash.bytePool, termsHash.termBytePool, termsHash.bytesUsed, nextPerField, fieldInfo.name, fieldInfo.GetIndexOptions())
    {
        this.fieldState = invertState;
        this.fieldInfo = fieldInfo;
        hasFreq = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS);
        hasProx = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        hasOffsets = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        isTermDoc = fieldInfo.IsTermDocField();
    }

    internal override void Finish()
    {
        base.Finish();
        if (sawPayloads)
        {
            fieldInfo.SetStorePayloads();
        }
    }

    internal override bool Start(IndexableField f, bool first)
    {
        base.Start(f, first);
        termFreqAtt = fieldState.termFreqAttribute;
        payloadAttribute = fieldState.payloadAttribute;
        offsetAttribute = fieldState.offsetAttribute;
        return true;
    }

    internal void WriteProx(int termID, int proxCode)
    {
        if (payloadAttribute == null)
        {
            WriteVInt(1, proxCode << 1);
        }
        else
        {
            BytesRef payload = payloadAttribute.GetPayload();
            if (payload != null && payload.length > 0)
            {
                WriteVInt(1, (proxCode << 1) | 1);
                WriteVInt(1, payload.length);
                WriteBytes(1, payload.bytes, payload.offset, payload.length);
                sawPayloads = true;
            }
            else
            {
                WriteVInt(1, proxCode << 1);
            }
        }

        if (Asserts.Enabled && !(postingsArray == freqProxPostingsArray))
            throw new InvalidOperationException("postingsArray==freqProxPostingsArray");
        freqProxPostingsArray.lastPositions[termID] = fieldState.position;
    }

    internal void WriteOffsets(int termID, int offsetAccum)
    {
        int startOffset = offsetAccum + offsetAttribute.StartOffset();
        int endOffset = offsetAccum + offsetAttribute.EndOffset();
        if (Asserts.Enabled && !(startOffset - freqProxPostingsArray.lastOffsets[termID] >= 0))
            throw new InvalidOperationException("startOffset-freqProxPostingsArray.lastOffsets[termID]>=0");
        WriteVInt(1, startOffset - freqProxPostingsArray.lastOffsets[termID]);
        WriteVInt(1, endOffset - startOffset);
        freqProxPostingsArray.lastOffsets[termID] = startOffset;
    }

    internal override void NewTerm(int termID, int docID)
    {
        // First time we're seeing this term since the last
        // flush
        Lucene.Index.FreqProxTermsWriterPerField.FreqProxPostingsArray postings = freqProxPostingsArray;
        postings.lastDocIDs[termID] = docID;
        if (!hasFreq)
        {
            if (Asserts.Enabled && !(postings.termFreqs == null))
                throw new InvalidOperationException("postings.termFreqs==null");
            postings.lastDocCodes[termID] = docID;
            fieldState.maxTermFrequency = Math.Max(1, fieldState.maxTermFrequency);
        }
        else
        {
            postings.lastDocCodes[termID] = docID << 1;
            postings.termFreqs[termID] = GetTermFreq();
            if (hasProx)
            {
                WriteProx(termID, fieldState.position);
                if (hasOffsets)
                {
                    WriteOffsets(termID, fieldState.offset);
                }
            }
            else
            {
                if (Asserts.Enabled && !(!hasOffsets))
                    throw new InvalidOperationException("!hasOffsets");
            }

            fieldState.maxTermFrequency = Math.Max(postings.termFreqs[termID], fieldState.maxTermFrequency);
        }

        fieldState.uniqueTermCount++;
    }

    internal override void AddTerm(int termID, int docID)
    {
        Lucene.Index.FreqProxTermsWriterPerField.FreqProxPostingsArray postings = freqProxPostingsArray;
        if (Asserts.Enabled && !(!hasFreq || postings.termFreqs[termID] > 0))
            throw new InvalidOperationException("!hasFreq||postings.termFreqs[termID]>0");
        if (!hasFreq)
        {
            if (Asserts.Enabled && !(postings.termFreqs == null))
                throw new InvalidOperationException("postings.termFreqs==null");
            if (termFreqAtt != null && termFreqAtt.GetTermFrequency() != 1)
            {
                throw new InvalidOperationException("field \"" + GetFieldName() + "\": must index term freq while using custom TermFrequencyAttribute");
            }

            if (docID != postings.lastDocIDs[termID])
            {
                // New document; now encode docCode for previous doc:
                if (Asserts.Enabled && !(docID > postings.lastDocIDs[termID]))
                    throw new InvalidOperationException("docID>postings.lastDocIDs[termID]");
                WriteVInt(0, postings.lastDocCodes[termID]);
                postings.lastDocCodes[termID] = docID - postings.lastDocIDs[termID];
                postings.lastDocIDs[termID] = docID;
                fieldState.uniqueTermCount++;
            }
        }
        else if (docID != postings.lastDocIDs[termID])
        {
            if (Asserts.Enabled && !(docID > postings.lastDocIDs[termID]))
                throw new InvalidOperationException("id: " + docID + " postings ID: " + postings.lastDocIDs[termID] + " termID: " + termID);
            // Term not yet seen in the current doc but previously
            // seen in other doc(s) since the last flush
            // Now that we know doc freq for previous doc,
            // write it & lastDocCode
            if (1 == postings.termFreqs[termID])
            {
                WriteVInt(0, postings.lastDocCodes[termID] | 1);
            }
            else
            {
                WriteVInt(0, postings.lastDocCodes[termID]);
                WriteVInt(0, postings.termFreqs[termID]);
            }

            // Init freq for the current document
            postings.termFreqs[termID] = GetTermFreq();
            fieldState.maxTermFrequency = Math.Max(postings.termFreqs[termID], fieldState.maxTermFrequency);
            postings.lastDocCodes[termID] = (docID - postings.lastDocIDs[termID]) << 1;
            postings.lastDocIDs[termID] = docID;
            if (hasProx)
            {
                WriteProx(termID, fieldState.position);
                if (hasOffsets)
                {
                    postings.lastOffsets[termID] = 0;
                    WriteOffsets(termID, fieldState.offset);
                }
            }
            else
            {
                if (Asserts.Enabled && !(!hasOffsets))
                    throw new InvalidOperationException("!hasOffsets");
            }

            fieldState.uniqueTermCount++;
        }
        else
        {
            if (isTermDoc)
            {
                throw new DuplicateTermException("field '" + GetFieldName() + "' has duplicate term");
            }

            postings.termFreqs[termID] = checked(postings.termFreqs[termID] + GetTermFreq());
            fieldState.maxTermFrequency = Math.Max(fieldState.maxTermFrequency, postings.termFreqs[termID]);
            if (hasProx)
            {
                WriteProx(termID, fieldState.position - postings.lastPositions[termID]);
                if (hasOffsets)
                {
                    WriteOffsets(termID, fieldState.offset);
                }
            }
        }
    }

    private int GetTermFreq()
    {
        int freq = termFreqAtt == null ? 1 : termFreqAtt.GetTermFrequency();
        if (freq != 1)
        {
            if (hasProx)
            {
                throw new InvalidOperationException("field \"" + GetFieldName() + "\": cannot index positions while using custom TermFrequencyAttribute");
            }
        }

        return freq;
    }

    internal override void NewPostingsArray()
    {
        freqProxPostingsArray = (Lucene.Index.FreqProxTermsWriterPerField.FreqProxPostingsArray)(postingsArray);
    }

    internal override ParallelPostingsArray CreatePostingsArray(int size)
    {
        bool hasFreq = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS);
        bool hasProx = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        bool hasOffsets = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        return new Lucene.Index.FreqProxTermsWriterPerField.FreqProxPostingsArray(size, hasFreq, hasProx, hasOffsets);
    }

    internal sealed class FreqProxPostingsArray : ParallelPostingsArray
    {
        public FreqProxPostingsArray(int size, bool writeFreqs, bool writeProx, bool writeOffsets) : base(size)
        {
            if (writeFreqs)
            {
                termFreqs = new int[size];
            }

            lastDocIDs = new int[size];
            lastDocCodes = new int[size];
            if (writeProx)
            {
                lastPositions = new int[size];
                if (writeOffsets)
                {
                    lastOffsets = new int[size];
                }
            }
            else
            {
                if (Asserts.Enabled && !(!writeOffsets))
                    throw new InvalidOperationException("!writeOffsets");
            } // System.out.println("PA init freqs=" + writeFreqs + " pos=" + writeProx + " offs=" +
        // writeOffsets);
        }

        // # times this term occurs in the current doc
        internal int[] termFreqs;
        // Last docID where this term occurred
        internal int[] lastDocIDs;
        // Code for prior doc
        internal int[] lastDocCodes;
        // Last position where this term occurred
        internal int[] lastPositions;
        // Last endOffset where this term occurred
        internal int[] lastOffsets;
        internal override ParallelPostingsArray NewInstance(int size)
        {
            return new Lucene.Index.FreqProxTermsWriterPerField.FreqProxPostingsArray(size, termFreqs != null, lastPositions != null, lastOffsets != null);
        }

        internal override void CopyTo(ParallelPostingsArray toArray, int numToCopy)
        {
            if (Asserts.Enabled && !(toArray is Lucene.Index.FreqProxTermsWriterPerField.FreqProxPostingsArray))
                throw new InvalidOperationException("toArrayisLucene.Index.FreqProxTermsWriterPerField.FreqProxPostingsArray");
            Lucene.Index.FreqProxTermsWriterPerField.FreqProxPostingsArray to = (Lucene.Index.FreqProxTermsWriterPerField.FreqProxPostingsArray)(toArray);
            base.CopyTo(toArray, numToCopy);
            Array.Copy(lastDocIDs, 0, to.lastDocIDs, 0, numToCopy);
            Array.Copy(lastDocCodes, 0, to.lastDocCodes, 0, numToCopy);
            if (lastPositions != null)
            {
                if (Asserts.Enabled && !(to.lastPositions != null))
                    throw new InvalidOperationException("to.lastPositions!=null");
                Array.Copy(lastPositions, 0, to.lastPositions, 0, numToCopy);
            }

            if (lastOffsets != null)
            {
                if (Asserts.Enabled && !(to.lastOffsets != null))
                    throw new InvalidOperationException("to.lastOffsets!=null");
                Array.Copy(lastOffsets, 0, to.lastOffsets, 0, numToCopy);
            }

            if (termFreqs != null)
            {
                if (Asserts.Enabled && !(to.termFreqs != null))
                    throw new InvalidOperationException("to.termFreqs!=null");
                Array.Copy(termFreqs, 0, to.termFreqs, 0, numToCopy);
            }
        }

        internal override int BytesPerPosting()
        {
            int bytes = ParallelPostingsArray.BYTES_PER_POSTING + 2 * sizeof(int);
            if (lastPositions != null)
            {
                bytes += sizeof(int);
            }

            if (lastOffsets != null)
            {
                bytes += sizeof(int);
            }

            if (termFreqs != null)
            {
                bytes += sizeof(int);
            }

            return bytes;
        }
    }
}