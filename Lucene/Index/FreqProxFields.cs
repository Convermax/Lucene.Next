using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Implements limited (iterators only, no stats) <see cref="Fields"/> interface over the in-RAM buffered
/// fields/terms/postings, to flush postings through the PostingsFormat.
/// </summary>
internal class FreqProxFields : Fields
{
    internal readonly LinkedHashMap<string, FreqProxTermsWriterPerField> fields = new LinkedHashMap<string, FreqProxTermsWriterPerField>();
    public FreqProxFields(IList<FreqProxTermsWriterPerField> fieldList)
    {
        // NOTE: fields are already sorted by field name
        foreach (FreqProxTermsWriterPerField field in fieldList)
        {
            fields.Put(field.FieldName, field);
        }
    }

    public override IEnumerator<string> GetEnumerator()
    {
        return fields.KeySet().GetEnumerator();
    }

    public override Terms GetTerms(string field)
    {
        FreqProxTermsWriterPerField? perField = fields.GetValueOrDefault(field);
        return perField == null ? null : new FreqProxTerms(perField);
    }

    public override int Count
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    private class FreqProxTerms : Terms
    {
        internal readonly FreqProxTermsWriterPerField terms;
        public FreqProxTerms(FreqProxTermsWriterPerField terms)
        {
            this.terms = terms;
        }

        public override TermsEnum GetIterator()
        {
            FreqProxTermsEnum termsEnum = new FreqProxTermsEnum(terms);
            termsEnum.Reset();
            return termsEnum;
        }

        public override long Count
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override long SumTotalTermFreq
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override long SumDocFreq
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override int DocCount
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override bool HasFreqs => terms.indexOptions.Subsumes(IndexOptions.DocsAndFreqs);

        public override bool HasOffsets
        {
            get
            {
                // NOTE: the in-memory buffer may have indexed offsets
                // because that's what FieldInfo said when we started,
                // but during indexing this may have been downgraded:
                return terms.indexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositionsAndOffsets);
            }
        }

        public override bool HasPositions
        {
            get
            {
                // NOTE: the in-memory buffer may have indexed positions
                // because that's what FieldInfo said when we started,
                // but during indexing this may have been downgraded:
                return terms.indexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositions);
            }
        }

        public override bool HasPayloads => terms.sawPayloads;
    }

    private class FreqProxTermsEnum : BaseTermsEnum
    {
        internal readonly FreqProxTermsWriterPerField terms;
        internal readonly BytesRefBlockPool termsPool;
        internal readonly int[] sortedTermIDs;
        internal readonly FreqProxTermsWriterPerField.FreqProxPostingsArray postingsArray;
        internal readonly BytesRef scratch = new BytesRef();
        internal readonly int numTerms;
        internal int ord;
        internal FreqProxTermsEnum(FreqProxTermsWriterPerField terms)
        {
            this.terms = terms;
            this.termsPool = new BytesRefBlockPool(terms.bytePool);
            this.numTerms = terms.NumTerms;
            sortedTermIDs = terms.SortedTermIDs;
            if (Asserts.Enabled && !(sortedTermIDs != null))
                throw new InvalidOperationException("sortedTermIDs!=null");
            postingsArray = (FreqProxTermsWriterPerField.FreqProxPostingsArray)terms.postingsArray;
        }

        public virtual void Reset()
        {
            ord = -1;
        }

        public override TermsEnum.SeekStatus SeekCeil(BytesRef text)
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
                    if (Asserts.Enabled && !(Term.CompareTo(text) == 0))
                        throw new InvalidOperationException("Term().CompareTo(text)==0");
                    return SeekStatus.Found;
                }
            }

            // not found:
            ord = lo;
            if (ord >= numTerms)
            {
                return SeekStatus.End;
            }
            else
            {
                int textStart = postingsArray.textStarts[sortedTermIDs[ord]];
                termsPool.FillBytesRef(scratch, textStart);
                if (Asserts.Enabled && !(Term.CompareTo(text) > 0))
                    throw new InvalidOperationException("Term().CompareTo(text)>0");
                return SeekStatus.NotFound;
            }
        }

        public override void SeekExact(long ord)
        {
            this.ord = (int)ord;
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

        public override BytesRef Term => scratch;

        public override long Ord => ord;

        public override int DocFreq
        {
            get
            {
                // We do not store this per-term, and we cannot
                // implement this at merge time w/o an added pass
                // through the postings:
                throw new NotSupportedException();
            }
        }

        public override long TotalTermFreq
        {
            get
            {
                // We do not store this per-term, and we cannot
                // implement this at merge time w/o an added pass
                // through the postings:
                throw new NotSupportedException();
            }
        }

        public override PostingsEnum GetPostings(PostingsEnum reuse, int flags)
        {
            if (PostingsEnum.FeatureRequested(flags, PostingsEnum.Positions))
            {
                FreqProxPostingsEnum posEnum;
                if (!terms.hasProx)
                {
                    // Caller wants positions but we didn't index them;
                    // don't lie:
                    throw new ArgumentException("did not index positions");
                }

                if (!terms.hasOffsets && PostingsEnum.FeatureRequested(flags, PostingsEnum.Offsets))
                {
                    // Caller wants offsets but we didn't index them;
                    // don't lie:
                    throw new ArgumentException("did not index offsets");
                }

                if (reuse is FreqProxPostingsEnum fppe)
                {
                    posEnum = fppe;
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
            if (!terms.hasFreq && PostingsEnum.FeatureRequested(flags, PostingsEnum.Freqs))
            {
                // Caller wants freqs but we didn't index them;
                // don't lie:
                throw new ArgumentException("did not index freq");
            }

            if (reuse is FreqProxDocsEnum fpde)
            {
                docsEnum = fpde;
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

        public override ImpactsEnum GetImpacts(int flags)
        {
            throw new NotSupportedException();
        }

        /// <summary>
        /// <para>
        /// Expert: Returns the TermsEnums internal state to position the TermsEnum without re-seeking
        /// the term dictionary.
        /// </para>
        /// <para>
        /// NOTE: A seek by <see cref="Lucene.Index.TermState"/> might not capture the <see cref="AttributeSource"/>'s state.
        /// Callers must maintain the <see cref="AttributeSource"/> states separately
        /// </para>
        /// </summary>
        /// <seealso cref="Lucene.Index.TermState"/>
        /// <seealso cref="SeekExact"/>
        public override TermState GetTermState()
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
        internal readonly FreqProxTermsWriterPerField.FreqProxPostingsArray postingsArray;
        internal readonly ByteSliceReader reader = new ByteSliceReader();
        internal readonly bool readTermFreq;
        internal int docID = -1;
        internal int freq;
        internal bool ended;
        internal int termID;
        public FreqProxDocsEnum(FreqProxTermsWriterPerField terms, FreqProxTermsWriterPerField.FreqProxPostingsArray postingsArray)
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

        public override int DocID => docID;

        public override int Freq
        {
            get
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
        }

        public override int NextPosition()
        {
            return -1;
        }

        public override int StartOffset => -1;

        public override int EndOffset => -1;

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

            if (reader.Eof)
            {
                if (ended)
                {
                    return NoMoreDocs;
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

                if (Asserts.Enabled && !(docID != postingsArray.lastDocIDs[termID]))
                    throw new InvalidOperationException("docID!=postingsArray.lastDocIDs[termID]");
            }

            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost
        {
            get
            {
                throw new NotSupportedException();
            }
        }
    }

    private class FreqProxPostingsEnum : PostingsEnum
    {
        internal readonly FreqProxTermsWriterPerField terms;
        internal readonly FreqProxTermsWriterPerField.FreqProxPostingsArray postingsArray;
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
        public FreqProxPostingsEnum(FreqProxTermsWriterPerField terms, FreqProxTermsWriterPerField.FreqProxPostingsArray postingsArray)
        {
            this.terms = terms;
            this.postingsArray = postingsArray;
            this.readOffsets = terms.hasOffsets;
            if (Asserts.Enabled && !terms.hasProx)
                throw new InvalidOperationException("terms.hasProx");
            if (Asserts.Enabled && !terms.hasFreq)
                throw new InvalidOperationException("terms.hasFreq");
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

        public override int DocID => docID;

        public override int Freq => freq;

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

            if (reader.Eof)
            {
                if (ended)
                {
                    return NoMoreDocs;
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

                if (Asserts.Enabled && !(docID != postingsArray.lastDocIDs[termID]))
                    throw new InvalidOperationException("docID!=postingsArray.lastDocIDs[termID]");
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

        public override long Cost
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override int NextPosition()
        {
            if (Asserts.Enabled && !(posLeft > 0))
                throw new InvalidOperationException("posLeft>0");
            posLeft--;
            int code = posReader.ReadVInt();
            pos += code >>> 1;
            if ((code & 1) != 0)
            {
                hasPayload = true;
                // has a payload
                payload.Length = posReader.ReadVInt();
                payload.GrowNoCopy(payload.Length);
                posReader.ReadBytes(payload.Bytes, 0, payload.Length);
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

        public override int StartOffset
        {
            get
            {
                if (!readOffsets)
                {
                    throw new InvalidOperationException("offsets were not indexed");
                }

                return startOffset;
            }
        }

        public override int EndOffset
        {
            get
            {
                if (!readOffsets)
                {
                    throw new InvalidOperationException("offsets were not indexed");
                }

                return endOffset;
            }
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
