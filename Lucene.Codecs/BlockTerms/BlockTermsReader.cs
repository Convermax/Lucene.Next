using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.BlockTerms;

/// <summary>
/// <para>
/// Handles a terms dict, but decouples all details of doc/freqs/positions reading to an instance of
/// <see cref="Lucene.Codecs.PostingsReaderBase"/>. This class is reusable for codecs that use a different format for
/// docs/freqs/positions (though codecs are also free to make their own terms dict impl).
/// </para>
/// <para>
/// This class also interacts with an instance of <see cref="TermsIndexReaderBase"/>, to abstract away
/// the specific implementation of the terms dict index.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class BlockTermsReader : FieldsProducer
{
    // Open input to the main terms dict file (_X.tis)
    private readonly IndexInput @in;
    // Reads the terms dict entries, to gather state to
    // produce DocsEnum on demand
    private readonly PostingsReaderBase postingsReader;
    private readonly TreeMap<string, FieldReader> fields = new TreeMap<string, FieldReader>();
    // Reads the terms index
    private TermsIndexReaderBase indexReader;
    // Used as key for the terms cache
    private class FieldAndTerm : ICloneable
    {
        internal string field;
        internal BytesRef term;
        public FieldAndTerm()
        {
        }

        public FieldAndTerm(FieldAndTerm other)
        {
            field = other.field;
            term = BytesRef.DeepCopyOf(other.term);
        }

        public override bool Equals(object _other)
        {
            FieldAndTerm other = (FieldAndTerm)_other;
            return other.field.Equals(field) && term.BytesEquals(other.term);
        }

        public virtual FieldAndTerm Clone()
        {
            return new FieldAndTerm(this);
        }

        public override int GetHashCode()
        {
            return field.GetHashCode() * 31 + term.GetHashCode();
        }

        object ICloneable.Clone()
        {
            return Clone();
        }
    }

    public BlockTermsReader(TermsIndexReaderBase indexReader, PostingsReaderBase postingsReader, SegmentReadState state)
    {
        this.postingsReader = postingsReader;
        string filename = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, BlockTermsWriter.TERMS_EXTENSION);
        @in = state.directory.OpenInput(filename, state.context);
        try
        {
            CodecUtil.CheckIndexHeader(@in, BlockTermsWriter.CODEC_NAME, BlockTermsWriter.VERSION_START, BlockTermsWriter.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            // Have PostingsReader init itself
            postingsReader.Init(@in, state);
            // NOTE: data file is too costly to verify checksum against all the bytes on open,
            // but for now we at least verify proper structure of the checksum footer: which looks
            // for FOOTER_MAGIC + algorithmID. This is cheap and can detect some forms of corruption
            // such as file truncation.
            CodecUtil.RetrieveChecksum(@in);
            // Read per-field details
            SeekDir(@in);
            int numFields = @in.ReadVInt();
            if (numFields < 0)
            {
                throw new CorruptIndexException("invalid number of fields: " + numFields, @in);
            }

            for (int i = 0; i < numFields; i++)
            {
                int field = @in.ReadVInt();
                long numTerms = @in.ReadVLong();
                if (Asserts.Enabled && !(numTerms >= 0))
                    throw new InvalidOperationException("numTerms>=0");
                long termsStartPointer = @in.ReadVLong();
                FieldInfo fieldInfo = state.fieldInfos.FieldInfo(field);
                long sumTotalTermFreq = @in.ReadVLong();
                // when frequencies are omitted, sumDocFreq=totalTermFreq and we only write one value
                long sumDocFreq = fieldInfo.GetIndexOptions() == IndexOptions.DOCS ? sumTotalTermFreq : @in.ReadVLong();
                int docCount = @in.ReadVInt();
                if (docCount < 0 || docCount > state.segmentInfo.MaxDoc())
                {
                    // #docs with field must be <= #docs
                    throw new CorruptIndexException("invalid docCount: " + docCount + " maxDoc: " + state.segmentInfo.MaxDoc(), @in);
                }

                if (sumDocFreq < docCount)
                {
                    // #postings must be >= #docs with field
                    throw new CorruptIndexException("invalid sumDocFreq: " + sumDocFreq + " docCount: " + docCount, @in);
                }

                if (sumTotalTermFreq < sumDocFreq)
                {
                    // #positions must be >= #postings
                    throw new CorruptIndexException("invalid sumTotalTermFreq: " + sumTotalTermFreq + " sumDocFreq: " + sumDocFreq, @in);
                }

                FieldReader previous = fields.Put(fieldInfo.name, new FieldReader(fieldInfo, numTerms, termsStartPointer, sumTotalTermFreq, sumDocFreq, docCount, this));
                if (previous != null)
                {
                    throw new CorruptIndexException("duplicate fields: " + fieldInfo.name, @in);
                }
            }
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, @in);
            throw;
        }

        this.indexReader = indexReader;
    }

    private void SeekDir(IndexInput input)
    {
        input.Seek(input.Length() - CodecUtil.FooterLength() - 8);
        long dirOffset = input.ReadLong();
        input.Seek(dirOffset);
    }

    public override void Dispose()
    {
        try
        {
            try
            {
                IOUtils.Dispose(indexReader);
            }
            finally
            {
                // null so if an app hangs on to us (ie, we are not
                // GCable, despite being closed) we still free most
                // ram
                indexReader = null;
                IOUtils.Dispose(@in);
            }
        }
        finally
        {
            IOUtils.Dispose(postingsReader);
        }
    }

    public override IEnumerator<string> GetEnumerator()
    {
        return Collections.UnmodifiableSet(fields.KeySet()).GetEnumerator();
    }

    public override Terms Terms(string field)
    {
        if (Asserts.Enabled && !(field != null))
            throw new InvalidOperationException("field!=null");
        return fields.GetValueOrDefault(field);
    }

    public override int Size()
    {
        return fields.Count();
    }

    private static readonly long FIELD_READER_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(FieldReader));
    private class FieldReader : Terms, IAccountable
    {
        internal readonly long numTerms;
        internal readonly FieldInfo fieldInfo;
        internal readonly long termsStartPointer;
        internal readonly long sumTotalTermFreq;
        internal readonly long sumDocFreq;
        internal readonly int docCount;
        internal FieldReader(FieldInfo fieldInfo, long numTerms, long termsStartPointer, long sumTotalTermFreq, long sumDocFreq, int docCount, BlockTermsReader pclass)
        {
            this.pclass = pclass;
            if (Asserts.Enabled && !(numTerms > 0))
                throw new InvalidOperationException("numTerms>0");
            this.fieldInfo = fieldInfo;
            this.numTerms = numTerms;
            this.termsStartPointer = termsStartPointer;
            this.sumTotalTermFreq = sumTotalTermFreq;
            this.sumDocFreq = sumDocFreq;
            this.docCount = docCount;
        }

        public virtual long RamBytesUsed()
        {
            return FIELD_READER_RAM_BYTES_USED;
        }

        public override TermsEnum GetEnumerator()
        {
            return new SegmentTermsEnum(this);
        }

        public override bool HasFreqs()
        {
            return fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS);
        }

        public override bool HasOffsets()
        {
            return fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        }

        public override bool HasPositions()
        {
            return fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        }

        public override bool HasPayloads()
        {
            return fieldInfo.HasPayloads();
        }

        public override long Size()
        {
            return numTerms;
        }

        public override long GetSumTotalTermFreq()
        {
            return sumTotalTermFreq;
        }

        public override long GetSumDocFreq()
        {
            return sumDocFreq;
        }

        public override int GetDocCount()
        {
            return docCount;
        }

        // Iterates through terms in this field
        private sealed class SegmentTermsEnum : BaseTermsEnum
        {
            private readonly IndexInput @in;
            private readonly BlockTermState state;
            private readonly bool doOrd;
            private readonly FieldAndTerm fieldTerm = new FieldAndTerm();
            private readonly TermsIndexReaderBase.FieldIndexEnum indexEnum;
            private readonly BytesRefBuilder term = new BytesRefBuilder();
            /* This is true if indexEnum is "still" seek'd to the index term
             for the current term. We set it to true on seeking, and then it
             remains valid until next() is called enough times to load another
             terms block: */
            private bool indexIsCurrent;
            /* True if we've already called .next() on the indexEnum, to "bracket"
             the current block of terms: */
            private bool didIndexNext;
            /* Next index term, bracketing the current block of terms; this is
             only valid if didIndexNext is true: */
            private BytesRef nextIndexTerm;
            /* True after seekExact(TermState), do defer seeking.  If the app then
             calls next() (which is not "typical"), then we'll do the real seek */
            private bool seekPending;
            private byte[] termSuffixes;
            private ByteArrayDataInput termSuffixesReader = new ByteArrayDataInput();
            /* Common prefix used for all terms in this block. */
            private int termBlockPrefix;
            /* How many terms in current block */
            private int blockTermCount;
            private byte[] docFreqBytes;
            private readonly ByteArrayDataInput freqReader = new ByteArrayDataInput();
            private int metaDataUpto;
            private byte[] bytes;
            private ByteArrayDataInput bytesReader;
            public SegmentTermsEnum(FieldReader pclass)
            {
                this.pclass = pclass;
                @in = this.pclass.pclass.@in.Clone();
                @in.Seek(this.pclass.termsStartPointer);
                indexEnum = this.pclass.pclass.indexReader.GetFieldEnum(this.pclass.fieldInfo);
                doOrd = this.pclass.pclass.indexReader.SupportsOrd();
                fieldTerm.field = this.pclass.fieldInfo.name;
                state = this.pclass.pclass.postingsReader.NewTermState();
                state.totalTermFreq = -1;
                state.ord = -1;
                termSuffixes = new byte[128];
                docFreqBytes = new byte[64]; // System.out.println("BTR.enum init this=" + this + " postingsReader=" + postingsReader);
            }

            // TODO: we may want an alternate mode here which is
            // "if you are about to return NOT_FOUND I won't use
            // the terms data from that"; eg FuzzyTermsEnum will
            // (usually) just immediately call seek again if we
            // return NOT_FOUND so it's a waste for us to fill in
            // the term that was actually NOT_FOUND
            public override TermsEnum.SeekStatus SeekCeil(BytesRef target)
            {
                if (indexEnum == null)
                {
                    throw new InvalidOperationException("terms index was not loaded");
                }

                bool doSeek = true;
                // See if we can avoid seeking, because target term
                // is after current term but before next index term:
                if (indexIsCurrent)
                {
                    int cmp = term.Get().CompareTo(target);
                    if (cmp == 0)
                    {
                        // Already at the requested term
                        return SeekStatus.FOUND;
                    }
                    else if (cmp < 0)
                    {
                        // Target term is after current term
                        if (!didIndexNext)
                        {
                            if (indexEnum.Next() == -1)
                            {
                                nextIndexTerm = null;
                            }
                            else
                            {
                                nextIndexTerm = indexEnum.Term();
                            }

                            // System.out.println("  now do index next() nextIndexTerm=" + (nextIndexTerm == null
                            // ? "null" : nextIndexTerm.utf8ToString()));
                            didIndexNext = true;
                        }

                        if (nextIndexTerm == null || target.CompareTo(nextIndexTerm) < 0)
                        {
                            // Optimization: requested term is within the
                            // same term block we are now in; skip seeking
                            // (but do scanning):
                            doSeek = false; // System.out.println("  skip seek: nextIndexTerm=" + (nextIndexTerm == null ? "null"
                                            // : nextIndexTerm.utf8ToString()));
                        }
                    }
                }

                if (doSeek)
                {
                    // System.out.println("  seek");
                    // Ask terms index to find biggest indexed term (=
                    // first term in a block) that's <= our text:
                    @in.Seek(indexEnum.Seek(target));
                    bool result = NextBlock();
                    // Block must exist since, at least, the indexed term
                    // is in the block:
                    if (Asserts.Enabled && !result)
                        throw new InvalidOperationException("result");
                    indexIsCurrent = true;
                    didIndexNext = false;
                    if (doOrd)
                    {
                        state.ord = indexEnum.Ord() - 1;
                    }

                    term.CopyBytes(indexEnum.Term()); // System.out.println("  seek: term=" + term.utf8ToString());
                }
                else
                {
                    // System.out.println("  skip seek");
                    if (state.termBlockOrd == blockTermCount && !NextBlock())
                    {
                        indexIsCurrent = false;
                        return SeekStatus.END;
                    }
                }

                seekPending = false;
                int common = 0;
                while (true)
                {
                    // First, see if target term matches common prefix
                    // in this block:
                    if (common < termBlockPrefix)
                    {
                        int cmp = (term.ByteAt(common) & 0xFF) - (target.bytes[target.offset + common] & 0xFF);
                        if (cmp < 0)
                        {
                            // TODO: maybe we should store common prefix
                            // in block header?  (instead of relying on
                            // last term of previous block)
                            // Target's prefix is after the common block
                            // prefix, so term cannot be in this block
                            // but it could be in next block.  We
                            // must scan to end-of-block to set common
                            // prefix for next block:
                            if (state.termBlockOrd < blockTermCount)
                            {
                                while (state.termBlockOrd < blockTermCount - 1)
                                {
                                    state.termBlockOrd++;
                                    state.ord++;
                                    termSuffixesReader.SkipBytes(termSuffixesReader.ReadVInt());
                                }

                                int suffix = termSuffixesReader.ReadVInt();
                                term.SetLength(termBlockPrefix + suffix);
                                term.Grow(term.Length());
                                termSuffixesReader.ReadBytes(term.Bytes(), termBlockPrefix, suffix);
                            }

                            state.ord++;
                            if (!NextBlock())
                            {
                                indexIsCurrent = false;
                                return SeekStatus.END;
                            }

                            common = 0;
                        }
                        else if (cmp > 0)
                        {
                            // Target's prefix is before the common prefix
                            // of this block, so we position to start of
                            // block and return NOT_FOUND:
                            if (Asserts.Enabled && !(state.termBlockOrd == 0))
                                throw new InvalidOperationException("state.termBlockOrd==0");
                            int suffix = termSuffixesReader.ReadVInt();
                            term.SetLength(termBlockPrefix + suffix);
                            term.Grow(term.Length());
                            termSuffixesReader.ReadBytes(term.Bytes(), termBlockPrefix, suffix);
                            return SeekStatus.NOT_FOUND;
                        }
                        else
                        {
                            common++;
                        }

                        continue;
                    }

                    // Test every term in this block
                    while (true)
                    {
                        state.termBlockOrd++;
                        state.ord++;
                        int suffix = termSuffixesReader.ReadVInt();
                        // We know the prefix matches, so just compare the new suffix:
                        int termLen = termBlockPrefix + suffix;
                        int bytePos = termSuffixesReader.GetPosition();
                        bool next = false;
                        int limit = target.offset + (termLen < target.length ? termLen : target.length);
                        int targetPos = target.offset + termBlockPrefix;
                        while (targetPos < limit)
                        {
                            int cmp = (termSuffixes[bytePos++] & 0xFF) - (target.bytes[targetPos++] & 0xFF);
                            if (cmp < 0)
                            {
                                // Current term is still before the target;
                                // keep scanning
                                next = true;
                                break;
                            }
                            else if (cmp > 0)
                            {
                                // Done!  Current term is after target. Stop
                                // here, fill in real term, return NOT_FOUND.
                                term.SetLength(termBlockPrefix + suffix);
                                term.Grow(term.Length());
                                termSuffixesReader.ReadBytes(term.Bytes(), termBlockPrefix, suffix);
                                // System.out.println("  NOT_FOUND");
                                return SeekStatus.NOT_FOUND;
                            }
                        }

                        if (!next && target.length <= termLen)
                        {
                            term.SetLength(termBlockPrefix + suffix);
                            term.Grow(term.Length());
                            termSuffixesReader.ReadBytes(term.Bytes(), termBlockPrefix, suffix);
                            if (target.length == termLen)
                            {
                                // Done!  Exact match.  Stop here, fill in
                                // real term, return FOUND.
                                // System.out.println("  FOUND");
                                return SeekStatus.FOUND;
                            }
                            else
                            {
                                // System.out.println("  NOT_FOUND");
                                return SeekStatus.NOT_FOUND;
                            }
                        }

                        if (state.termBlockOrd == blockTermCount)
                        {
                            // Must pre-fill term for next block's common prefix
                            term.SetLength(termBlockPrefix + suffix);
                            term.Grow(term.Length());
                            termSuffixesReader.ReadBytes(term.Bytes(), termBlockPrefix, suffix);
                            break;
                        }
                        else
                        {
                            termSuffixesReader.SkipBytes(suffix);
                        }
                    }

                    if (Asserts.Enabled && !indexIsCurrent)
                        throw new InvalidOperationException("indexIsCurrent");
                    if (!NextBlock())
                    {
                        // System.out.println("  END");
                        indexIsCurrent = false;
                        return SeekStatus.END;
                    }

                    common = 0;
                }
            }

            public override BytesRef Next()
            {
                // System.out.println("BTR.next() seekPending=" + seekPending + " pendingSeekCount=" +
                // state.termBlockOrd);
                // If seek was previously called and the term was cached,
                // usually caller is just going to pull a D/&PEnum or get
                // docFreq, etc.  But, if they then call next(),
                // this method catches up all internal state so next()
                // works properly:
                if (seekPending)
                {
                    if (Asserts.Enabled && !(!indexIsCurrent))
                        throw new InvalidOperationException("!indexIsCurrent");
                    @in.Seek(state.blockFilePointer);
                    int pendingSeekCount = state.termBlockOrd;
                    bool result = NextBlock();
                    long savOrd = state.ord;
                    // Block must exist since seek(TermState) was called w/ a
                    // TermState previously returned by this enum when positioned
                    // on a real term:
                    if (Asserts.Enabled && !result)
                        throw new InvalidOperationException("result");
                    while (state.termBlockOrd < pendingSeekCount)
                    {
                        BytesRef nextResult = _next();
                        if (Asserts.Enabled && !(nextResult != null))
                            throw new InvalidOperationException("nextResult!=null");
                    }

                    seekPending = false;
                    state.ord = savOrd;
                }

                return _next();
            }

            /* Decodes only the term bytes of the next term.  If caller then asks for
             metadata, ie docFreq, totalTermFreq or pulls a D/&PEnum, we then (lazily)
             decode all metadata up to the current term. */
            private BytesRef _next()
            {
                // System.out.println("BTR._next seg=" + segment + " this=" + this + " termCount=" +
                // state.termBlockOrd + " (vs " + blockTermCount + ")");
                if (state.termBlockOrd == blockTermCount && !NextBlock())
                {
                    // System.out.println("  eof");
                    indexIsCurrent = false;
                    return null;
                }

                // TODO: cutover to something better for these ints!  simple64?
                int suffix = termSuffixesReader.ReadVInt();
                term.SetLength(termBlockPrefix + suffix);
                term.Grow(term.Length());
                termSuffixesReader.ReadBytes(term.Bytes(), termBlockPrefix, suffix);
                state.termBlockOrd++;
                // NOTE: meaningless in the non-ord case
                state.ord++;
                // System.out.println("  return term=" + fieldInfo.name + ":" + term.utf8ToString() + " " +
                // term + " tbOrd=" + state.termBlockOrd);
                return term.Get();
            }

            public override BytesRef Term()
            {
                return term.Get();
            }

            public override int DocFreq()
            {
                // System.out.println("BTR.docFreq");
                DecodeMetaData();
                // System.out.println("  return " + state.docFreq);
                return state.docFreq;
            }

            public override long TotalTermFreq()
            {
                DecodeMetaData();
                return state.totalTermFreq;
            }

            public override PostingsEnum Postings(PostingsEnum reuse, int flags)
            {
                // System.out.println("BTR.docs this=" + this);
                DecodeMetaData();
                // System.out.println("BTR.docs:  state.docFreq=" + state.docFreq);
                return this.pclass.pclass.postingsReader.Postings(this.pclass.fieldInfo, state, reuse, flags);
            }

            public override ImpactsEnum Impacts(int flags)
            {
                DecodeMetaData();
                return this.pclass.pclass.postingsReader.Impacts(this.pclass.fieldInfo, state, flags);
            }

            public override void SeekExact(BytesRef target, TermState otherState)
            {
                // System.out.println("BTR.seekExact termState target=" + target.utf8ToString() + " " +
                // target + " this=" + this);
                if (Asserts.Enabled && !(otherState != null && otherState is BlockTermState))
                    throw new InvalidOperationException("otherState!=null&&otherStateisBlockTermState");
                if (Asserts.Enabled && !(!doOrd || ((BlockTermState)otherState).ord < this.pclass.numTerms))
                    throw new InvalidOperationException("!doOrd||((BlockTermState)(otherState)).ord<numTerms");
                state.CopyFrom(otherState);
                seekPending = true;
                indexIsCurrent = false;
                term.CopyBytes(target);
            }

            public override TermState TermState()
            {
                // System.out.println("BTR.termState this=" + this);
                DecodeMetaData();
                TermState ts = state.Clone();
                // System.out.println("  return ts=" + ts);
                return ts;
            }

            public override void SeekExact(long ord)
            {
                // System.out.println("BTR.seek by ord ord=" + ord);
                if (indexEnum == null)
                {
                    throw new InvalidOperationException("terms index was not loaded");
                }

                if (Asserts.Enabled && !(ord < this.pclass.numTerms))
                    throw new InvalidOperationException("ord<numTerms");
                // TODO: if ord is in same terms block and
                // after current ord, we should avoid this seek just
                // like we do in the seek(BytesRef) case
                @in.Seek(indexEnum.Seek(ord));
                bool result = NextBlock();
                // Block must exist since ord < numTerms:
                if (Asserts.Enabled && !result)
                    throw new InvalidOperationException("result");
                indexIsCurrent = true;
                didIndexNext = false;
                seekPending = false;
                state.ord = indexEnum.Ord() - 1;
                if (Asserts.Enabled && !(state.ord >= -1))
                    throw new InvalidOperationException("ord=" + state.ord);
                term.CopyBytes(indexEnum.Term());
                // Now, scan:
                int left = (int)(ord - state.ord);
                while (left > 0)
                {
                    BytesRef term = _next();
                    if (Asserts.Enabled && !(term != null))
                        throw new InvalidOperationException("term!=null");
                    left--;
                    if (Asserts.Enabled && !indexIsCurrent)
                        throw new InvalidOperationException("indexIsCurrent");
                }
            }

            public override long Ord()
            {
                if (!doOrd)
                {
                    throw new NotSupportedException();
                }

                return state.ord;
            }

            /* Does initial decode of next block of terms; this
             doesn't actually decode the docFreq, totalTermFreq,
             postings details (frq/prx offset, etc.) metadata;
             it just loads them as byte[] blobs which are then
             decoded on-demand if the metadata is ever requested
             for any term in this block.  This enables terms-only
             intensive consumes (eg certain MTQs, respelling) to
             not pay the price of decoding metadata they won't
             use. */
            private bool NextBlock()
            {
                // TODO: we still lazy-decode the byte[] for each
                // term (the suffix), but, if we decoded
                // all N terms up front then seeking could do a fast
                // bsearch w/in the block...
                // System.out.println("BTR.nextBlock() fp=" + in.getFilePointer() + " this=" + this);
                state.blockFilePointer = @in.GetFilePointer();
                blockTermCount = @in.ReadVInt();
                // System.out.println("  blockTermCount=" + blockTermCount);
                if (blockTermCount == 0)
                {
                    return false;
                }

                termBlockPrefix = @in.ReadVInt();
                // term suffixes:
                int len = @in.ReadVInt();
                if (termSuffixes.Length < len)
                {
                    termSuffixes = new byte[ArrayUtil.Oversize(len, 1)];
                }

                // System.out.println("  termSuffixes len=" + len);
                @in.ReadBytes(termSuffixes, 0, len);
                termSuffixesReader.Reset(termSuffixes, 0, len);
                // docFreq, totalTermFreq
                len = @in.ReadVInt();
                if (docFreqBytes.Length < len)
                {
                    docFreqBytes = new byte[ArrayUtil.Oversize(len, 1)];
                }

                // System.out.println("  freq bytes len=" + len);
                @in.ReadBytes(docFreqBytes, 0, len);
                freqReader.Reset(docFreqBytes, 0, len);
                // metadata
                len = @in.ReadVInt();
                if (bytes == null)
                {
                    bytes = new byte[ArrayUtil.Oversize(len, 1)];
                    bytesReader = new ByteArrayDataInput();
                }
                else if (bytes.Length < len)
                {
                    bytes = new byte[ArrayUtil.Oversize(len, 1)];
                }

                @in.ReadBytes(bytes, 0, len);
                bytesReader.Reset(bytes, 0, len);
                metaDataUpto = 0;
                state.termBlockOrd = 0;
                indexIsCurrent = false;
                return true;
            }

            private void DecodeMetaData()
            {
                // System.out.println("BTR.decodeMetadata mdUpto=" + metaDataUpto + " vs termCount=" +
                // state.termBlockOrd + " state=" + state);
                if (!seekPending)
                {
                    // TODO: cutover to random-access API
                    // here.... really stupid that we have to decode N
                    // wasted term metadata just to get to the N+1th
                    // that we really need...
                    // lazily catch up on metadata decode:
                    int limit = state.termBlockOrd;
                    bool absolute = metaDataUpto == 0;
                    // TODO: better API would be "jump straight to term=N"???
                    while (metaDataUpto < limit)
                    {
                        // System.out.println("  decode mdUpto=" + metaDataUpto);
                        // TODO: we could make "tiers" of metadata, ie,
                        // decode docFreq/totalTF but don't decode postings
                        // metadata; this way caller could get
                        // docFreq/totalTF w/o paying decode cost for
                        // postings
                        // TODO: if docFreq were bulk decoded we could
                        // just skipN here:
                        // docFreq, totalTermFreq
                        state.docFreq = freqReader.ReadVInt();
                        // System.out.println("    dF=" + state.docFreq);
                        if (this.pclass.fieldInfo.GetIndexOptions() == IndexOptions.DOCS)
                        {
                            // all postings have tf=1
                            state.totalTermFreq = state.docFreq;
                        }
                        else
                        {
                            state.totalTermFreq = state.docFreq + freqReader.ReadVLong(); // System.out.println("    totTF=" + state.totalTermFreq);
                        }

                        this.pclass.pclass.// metadata
                        postingsReader.DecodeTerm(bytesReader, this.pclass.fieldInfo, state, absolute);
                        metaDataUpto++;
                        absolute = false;
                    }
                }
                else
                {
                }
            }

            private readonly FieldReader pclass;
        }

        private readonly BlockTermsReader pclass;
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(index=" + indexReader + ",delegate=" + postingsReader + ")";
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        // verify terms
        CodecUtil.ChecksumEntireFile(@in, merge);
        // verify postings
        postingsReader.CheckIntegrity(merge);
    }
}
