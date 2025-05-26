using static Org.Apache.Lucene.Index.FreqProxTermsWriterPerField;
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
internal class FreqProxFields : Fields
{
    internal readonly Dictionary<string, FreqProxTermsWriterPerField> fields = new LinkedHashMap();
    public FreqProxFields(IList<FreqProxTermsWriterPerField> fieldList)
    {
        // NOTE: fields are already sorted by field name
        foreach (FreqProxTermsWriterPerField field in fieldList)
        {
            fields.Put(field.GetFieldName(), field);
        }
    }

    public override IEnumerator<string> GetEnumerator()
    {
        return fields.KeySet().GetEnumerator();
    }

    public override Terms Terms(string field)
    {
        FreqProxTermsWriterPerField perField = fields[field];
        return perField == null ? null : new FreqProxTerms(perField);
    }

    public override int Size()
    {
        throw new NotSupportedException();
    }

    private class FreqProxTerms : Terms
    {
        internal readonly FreqProxTermsWriterPerField terms;
        public FreqProxTerms(FreqProxTermsWriterPerField terms)
        {
            this.terms = terms;
        }

        public override Org.Apache.Lucene.Index.TermsEnum GetEnumerator()
        {
            FreqProxTermsEnum termsEnum = new FreqProxTermsEnum(terms);
            termsEnum.Reset();
            return termsEnum;
        }

        public override long Size()
        {
            throw new NotSupportedException();
        }

        public override long GetSumTotalTermFreq()
        {
            throw new NotSupportedException();
        }

        public override long GetSumDocFreq()
        {
            throw new NotSupportedException();
        }

        public override int GetDocCount()
        {
            throw new NotSupportedException();
        }

        public override bool HasFreqs()
        {
            return terms.indexOptions.CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0;
        }

        public override bool HasOffsets()
        {
            // NOTE: the in-memory buffer may have indexed offsets
            // because that's what FieldInfo said when we started,
            // but during indexing this may have been downgraded:
            return terms.indexOptions.CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
        }

        public override bool HasPositions()
        {
            // NOTE: the in-memory buffer may have indexed positions
            // because that's what FieldInfo said when we started,
            // but during indexing this may have been downgraded:
            return terms.indexOptions.CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
        }

        public override bool HasPayloads()
        {
            return terms.sawPayloads;
        }
    }

    private class FreqProxTermsEnum : BaseTermsEnum
    {
        internal readonly FreqProxTermsWriterPerField terms;
        internal readonly BytesRefBlockPool termsPool;
        internal readonly int[] sortedTermIDs;
        internal readonly Org.Apache.Lucene.Index.FreqProxTermsWriterPerField.FreqProxPostingsArray postingsArray;
        internal readonly BytesRef scratch = new BytesRef();
        internal readonly int numTerms;
        internal int ord;
        internal FreqProxTermsEnum(FreqProxTermsWriterPerField terms)
        {
            this.terms = terms;
            this.termsPool = new BytesRefBlockPool(terms.bytePool);
            this.numTerms = terms.GetNumTerms();
            sortedTermIDs = terms.GetSortedTermIDs();
            if (!(sortedTermIDs != null))
                Debug.Fail("sortedTermIDs!=null");
            postingsArray = (Org.Apache.Lucene.Index.FreqProxTermsWriterPerField.FreqProxPostingsArray)(terms.postingsArray);
        }

        public virtual void Reset()
        {
            ord = -1;
        }

        public override Org.Apache.Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text)
        {
            // TODO: we could instead keep the BytesRefHash
            // intact so this is a hash lookup
            // binary search:
            int lo = 0;
            int hi = numTerms - 1;
            while (hi >= lo)
            {
                int mid = (lo + hi) >>> 1;
                int textStart = postingsArray.textStarts[sortedTermIDs[mid]];
                termsPool.FillBytesRef(scratch, textStart);
                int cmp = scratch.CompareTo(text);
                if (cmp < 0)
                {
                    lo = mid + 1;
                }
                else if (cmp > 0)
                {
                    hi = mid - 1;
                }
                else
                {
                    // found:
                    ord = mid;
                    if (!(Term().CompareTo(text) == 0))
                        Debug.Fail("Term().CompareTo(text)==0");
                    return SeekStatus.FOUND;
                }
            }

            // not found:
            ord = lo;
            if (ord >= numTerms)
            {
                return SeekStatus.END;
            }
            else
            {
                int textStart = postingsArray.textStarts[sortedTermIDs[ord]];
                termsPool.FillBytesRef(scratch, textStart);
                if (!(Term().CompareTo(text) > 0))
                    Debug.Fail("Term().CompareTo(text)>0");
                return SeekStatus.NOT_FOUND;
            }
        }

        public override void SeekExact(long ord)
        {
            this.ord = (int)(ord);
            int textStart = postingsArray.textStarts[sortedTermIDs[this.ord]];
            termsPool.FillBytesRef(scratch, textStart);
        }

        public override BytesRef Next()
        {
            ord++;
            if (ord >= numTerms)
            {
                return null;
            }
            else
            {
                int textStart = postingsArray.textStarts[sortedTermIDs[ord]];
                termsPool.FillBytesRef(scratch, textStart);
                return scratch;
            }
        }

        public override BytesRef Term()
        {
            return scratch;
        }

        public override long Ord()
        {
            return ord;
        }

        public override int DocFreq()
        {
            // We do not store this per-term, and we cannot
            // implement this at merge time w/o an added pass
            // through the postings:
            throw new NotSupportedException();
        }

        public override long TotalTermFreq()
        {
            // We do not store this per-term, and we cannot
            // implement this at merge time w/o an added pass
            // through the postings:
            throw new NotSupportedException();
        }

        public override PostingsEnum Postings(PostingsEnum reuse, int flags)
        {
            if (PostingsEnum.FeatureRequested(flags, PostingsEnum.POSITIONS))
            {
                FreqProxPostingsEnum posEnum;
                if (!terms.hasProx)
                {
                    // Caller wants positions but we didn't index them;
                    // don't lie:
                    throw new ArgumentException("did not index positions");
                }

                if (!terms.hasOffsets && PostingsEnum.FeatureRequested(flags, PostingsEnum.OFFSETS))
                {
                    // Caller wants offsets but we didn't index them;
                    // don't lie:
                    throw new ArgumentException("did not index offsets");
                }

                if (reuse is FreqProxPostingsEnum)
                {
                    posEnum = (FreqProxPostingsEnum)(reuse);
                    if (posEnum.postingsArray != postingsArray)
                    {
                        posEnum = new FreqProxPostingsEnum(terms, postingsArray);
                    }
                }
                else
                {
                    posEnum = new FreqProxPostingsEnum(terms, postingsArray);
                }

                posEnum.Reset(sortedTermIDs[ord]);
                return posEnum;
            }

            FreqProxDocsEnum docsEnum;
            if (!terms.hasFreq && PostingsEnum.FeatureRequested(flags, PostingsEnum.FREQS))
            {
                // Caller wants freqs but we didn't index them;
                // don't lie:
                throw new ArgumentException("did not index freq");
            }

            if (reuse is FreqProxDocsEnum)
            {
                docsEnum = (FreqProxDocsEnum)(reuse);
                if (docsEnum.postingsArray != postingsArray)
                {
                    docsEnum = new FreqProxDocsEnum(terms, postingsArray);
                }
            }
            else
            {
                docsEnum = new FreqProxDocsEnum(terms, postingsArray);
            }

            docsEnum.Reset(sortedTermIDs[ord]);
            return docsEnum;
        }

        public override ImpactsEnum Impacts(int flags)
        {
            throw new NotSupportedException();
        }

        /// <summary>
        /// Expert: Returns the TermsEnums internal state to position the TermsEnum without re-seeking
        /// the term dictionary.
        /// 
        /// <p>NOTE: A seek by {@link TermState} might not capture the {@link AttributeSource}'s state.
        /// Callers must maintain the {@link AttributeSource} states separately
        /// </summary>
        /// <remarks>
        /// @seeTermState
        /// @see#seekExact(BytesRef, TermState)
        /// </remarks>
        public override TermState TermState()
        {
            return new AnonymousTermState();
        }

        private sealed class AnonymousTermState : TermState
        {
            public override void CopyFrom(TermState other)
            {
                throw new NotSupportedException();
            }
        }
    }

    private class FreqProxDocsEnum : PostingsEnum
    {
        internal readonly FreqProxTermsWriterPerField terms;
        internal readonly Org.Apache.Lucene.Index.FreqProxTermsWriterPerField.FreqProxPostingsArray postingsArray;
        internal readonly ByteSliceReader reader = new ByteSliceReader();
        internal readonly bool readTermFreq;
        internal int docID = -1;
        internal int freq;
        internal bool ended;
        internal int termID;
        public FreqProxDocsEnum(FreqProxTermsWriterPerField terms, Org.Apache.Lucene.Index.FreqProxTermsWriterPerField.FreqProxPostingsArray postingsArray)
        {
            this.terms = terms;
            this.postingsArray = postingsArray;
            this.readTermFreq = terms.hasFreq;
        }

        public virtual void Reset(int termID)
        {
            this.termID = termID;
            terms.InitReader(reader, termID, 0);
            ended = false;
            docID = -1;
        }

        public override int DocID()
        {
            return docID;
        }

        public override int Freq()
        {
            // Don't lie here ... don't want codecs writings lots
            // of wasted 1s into the index:
            if (!readTermFreq)
            {
                throw new InvalidOperationException("freq was not indexed");
            }
            else
            {
                return freq;
            }
        }

        public override int NextPosition()
        {
            return -1;
        }

        public override int StartOffset()
        {
            return -1;
        }

        public override int EndOffset()
        {
            return -1;
        }

        public override BytesRef GetPayload()
        {
            return null;
        }

        public override int NextDoc()
        {
            if (docID == -1)
            {
                docID = 0;
            }

            if (reader.Eof())
            {
                if (ended)
                {
                    return NO_MORE_DOCS;
                }
                else
                {
                    ended = true;
                    docID = postingsArray.lastDocIDs[termID];
                    if (readTermFreq)
                    {
                        freq = postingsArray.termFreqs[termID];
                    }
                }
            }
            else
            {
                int code = reader.ReadVInt();
                if (!readTermFreq)
                {
                    docID += code;
                }
                else
                {
                    docID += code >>> 1;
                    if ((code & 1) != 0)
                    {
                        freq = 1;
                    }
                    else
                    {
                        freq = reader.ReadVInt();
                    }
                }

                if (!(docID != postingsArray.lastDocIDs[termID]))
                    Debug.Fail("docID!=postingsArray.lastDocIDs[termID]");
            }

            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            throw new NotSupportedException();
        }
    }

    private class FreqProxPostingsEnum : PostingsEnum
    {
        internal readonly FreqProxTermsWriterPerField terms;
        internal readonly Org.Apache.Lucene.Index.FreqProxTermsWriterPerField.FreqProxPostingsArray postingsArray;
        internal readonly ByteSliceReader reader = new ByteSliceReader();
        internal readonly ByteSliceReader posReader = new ByteSliceReader();
        internal readonly bool readOffsets;
        internal int docID = -1;
        internal int freq;
        internal int pos;
        internal int startOffset;
        internal int endOffset;
        internal int posLeft;
        internal int termID;
        internal bool ended;
        internal bool hasPayload;
        internal BytesRefBuilder payload = new BytesRefBuilder();
        public FreqProxPostingsEnum(FreqProxTermsWriterPerField terms, Org.Apache.Lucene.Index.FreqProxTermsWriterPerField.FreqProxPostingsArray postingsArray)
        {
            this.terms = terms;
            this.postingsArray = postingsArray;
            this.readOffsets = terms.hasOffsets;
            if (!(terms.hasProx))
                Debug.Fail("terms.hasProx");
            if (!(terms.hasFreq))
                Debug.Fail("terms.hasFreq");
        }

        public virtual void Reset(int termID)
        {
            this.termID = termID;
            terms.InitReader(reader, termID, 0);
            terms.InitReader(posReader, termID, 1);
            ended = false;
            docID = -1;
            posLeft = 0;
        }

        public override int DocID()
        {
            return docID;
        }

        public override int Freq()
        {
            return freq;
        }

        public override int NextDoc()
        {
            if (docID == -1)
            {
                docID = 0;
            }

            while (posLeft != 0)
            {
                NextPosition();
            }

            if (reader.Eof())
            {
                if (ended)
                {
                    return NO_MORE_DOCS;
                }
                else
                {
                    ended = true;
                    docID = postingsArray.lastDocIDs[termID];
                    freq = postingsArray.termFreqs[termID];
                }
            }
            else
            {
                int code = reader.ReadVInt();
                docID += code >>> 1;
                if ((code & 1) != 0)
                {
                    freq = 1;
                }
                else
                {
                    freq = reader.ReadVInt();
                }

                if (!(docID != postingsArray.lastDocIDs[termID]))
                    Debug.Fail("docID!=postingsArray.lastDocIDs[termID]");
            }

            posLeft = freq;
            pos = 0;
            startOffset = 0;
            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            throw new NotSupportedException();
        }

        public override int NextPosition()
        {
            if (!(posLeft > 0))
                Debug.Fail("posLeft>0");
            posLeft--;
            int code = posReader.ReadVInt();
            pos += code >>> 1;
            if ((code & 1) != 0)
            {
                hasPayload = true;
                // has a payload
                payload.SetLength(posReader.ReadVInt());
                payload.GrowNoCopy(payload.Length());
                posReader.ReadBytes(payload.Bytes(), 0, payload.Length());
            }
            else
            {
                hasPayload = false;
            }

            if (readOffsets)
            {
                startOffset += posReader.ReadVInt();
                endOffset = startOffset + posReader.ReadVInt();
            }

            return pos;
        }

        public override int StartOffset()
        {
            if (!readOffsets)
            {
                throw new InvalidOperationException("offsets were not indexed");
            }

            return startOffset;
        }

        public override int EndOffset()
        {
            if (!readOffsets)
            {
                throw new InvalidOperationException("offsets were not indexed");
            }

            return endOffset;
        }

        public override BytesRef GetPayload()
        {
            if (hasPayload)
            {
                return payload.Get();
            }
            else
            {
                return null;
            }
        }
    }
}