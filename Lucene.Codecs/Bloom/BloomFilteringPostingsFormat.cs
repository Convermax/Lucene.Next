using Lucene.Store;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Automaton;
using static Lucene.Codecs.Bloom.FuzzySet;

namespace Lucene.Codecs.Bloom;

/// <summary>
/// <para>
/// A <see cref="Lucene.Codecs.PostingsFormat"/> useful for low doc-frequency fields such as primary keys. Bloom filters
/// are maintained in a ".blm" file which offers "fast-fail" for reads in segments known to have no
/// record of the key. A choice of delegate PostingsFormat is used to record all other Postings data.
/// </para>
/// <para>
/// A choice of <see cref="BloomFilterFactory"/> can be passed to tailor Bloom Filter settings on a
/// per-field basis. The default configuration is <see cref="DefaultBloomFilterFactory"/> which allocates a
/// ~8mb bitset and hashes values using <c>Lucene.Util.StringHelper.Murmurhash3_x64_128(BytesRef)</c>. This should be suitable for
/// most purposes.
/// </para>
/// <para>
/// The format of the blm file is as follows:
/// </para>
/// <list type="bullet">
/// <item><description>BloomFilter (.blm) --&gt; Header, DelegatePostingsFormatName, NumFilteredFields,
///       Filter^NumFilteredFields, Footer</description></item>
/// <item><description>Filter --&gt; FieldNumber, FuzzySet</description></item>
/// <item><description>FuzzySet --&gt;See <see cref="FuzzySet.Serialize(DataOutput)"/></description></item>
/// <item><description>Header --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteIndexHeader">IndexHeader</see></description></item>
/// <item><description>DelegatePostingsFormatName --&gt; String The name of
///       a ServiceProvider registered <see cref="Lucene.Codecs.PostingsFormat"/></description></item>
/// <item><description>NumFilteredFields --&gt; Uint32</description></item>
/// <item><description>FieldNumber --&gt; Uint32 The number of the field in this
///       segment</description></item>
/// <item><description>Footer --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteFooter">CodecFooter</see></description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class BloomFilteringPostingsFormat : PostingsFormat
{
    public static readonly string BLOOM_CODEC_NAME = "BloomFilter";
    public static readonly int VERSION_START = 3;
    public static readonly int VERSION_CURRENT = VERSION_START;
    /// <summary>
    /// Extension of Bloom Filters file
    /// </summary>
    internal static readonly string BLOOM_EXTENSION = "blm";
    private readonly BloomFilterFactory bloomFilterFactory;
    private readonly PostingsFormat delegatePostingsFormat;
    /// <summary>
    /// Creates Bloom filters for a selection of fields created in the index. This is recorded as a set
    /// of Bitsets held as a segment summary in an additional "blm" file. This PostingsFormat delegates
    /// to a choice of delegate PostingsFormat for encoding all other postings data.
    /// </summary>
    /// <param name="delegatePostingsFormat">The PostingsFormat that records all the non-bloom filter data
    ///     i.e. postings info.</param>
    /// <param name="bloomFilterFactory">The <see cref="BloomFilterFactory"/> responsible for sizing BloomFilters
    ///     appropriately</param>
    public BloomFilteringPostingsFormat(PostingsFormat delegatePostingsFormat, BloomFilterFactory bloomFilterFactory) : base(BLOOM_CODEC_NAME)
    {
        this.delegatePostingsFormat = delegatePostingsFormat;
        this.bloomFilterFactory = bloomFilterFactory;
    }

    /// <summary>
    /// Creates Bloom filters for a selection of fields created in the index. This is recorded as a set
    /// of Bitsets held as a segment summary in an additional "blm" file. This PostingsFormat delegates
    /// to a choice of delegate PostingsFormat for encoding all other postings data. This choice of
    /// constructor defaults to the <see cref="DefaultBloomFilterFactory"/> for configuring per-field
    /// BloomFilters.
    /// </summary>
    /// <param name="delegatePostingsFormat">The PostingsFormat that records all the non-bloom filter data
    ///     i.e. postings info.</param>
    public BloomFilteringPostingsFormat(PostingsFormat delegatePostingsFormat) : this(delegatePostingsFormat, new DefaultBloomFilterFactory())
    {
    }

    // Used only by core Lucene at read-time via Service Provider instantiation -
    // do not use at Write-time in application code.
    public BloomFilteringPostingsFormat() : this(null, new DefaultBloomFilterFactory())
    {
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        if (delegatePostingsFormat == null)
        {
            throw new NotSupportedException("Error - " + GetType().GetName() + " has been constructed without a choice of PostingsFormat");
        }

        FieldsConsumer fieldsConsumer = delegatePostingsFormat.FieldsConsumer(state);
        return new BloomFilteredFieldsConsumer(fieldsConsumer, state, this);
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        return new BloomFilteredFieldsProducer(state);
    }

    internal class BloomFilteredFieldsProducer : FieldsProducer
    {
        private FieldsProducer delegateFieldsProducer;
        internal Dictionary<string, FuzzySet> bloomsByFieldName = new Dictionary<string, FuzzySet>();
        public BloomFilteredFieldsProducer(SegmentReadState state)
        {
            string bloomFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, BLOOM_EXTENSION);
            try
            {
                using (ChecksumIndexInput bloomIn = state.directory.OpenChecksumInput(bloomFileName))
                {
                    CodecUtil.CheckIndexHeader(bloomIn, BLOOM_CODEC_NAME, VERSION_START, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                    // // Load the hash function used in the BloomFilter
                    // hashFunction = HashFunction.forName(bloomIn.readString());
                    // Load the delegate postings format
                    PostingsFormat delegatePostingsFormat = PostingsFormat.ForName(bloomIn.ReadString());
                    this.delegateFieldsProducer = delegatePostingsFormat.FieldsProducer(state);
                    int numBlooms = bloomIn.ReadInt();
                    for (int i = 0; i < numBlooms; i++)
                    {
                        int fieldNum = bloomIn.ReadInt();
                        FuzzySet bloom = FuzzySet.Deserialize(bloomIn);
                        FieldInfo fieldInfo = state.fieldInfos.FieldInfo(fieldNum);
                        bloomsByFieldName.Put(fieldInfo.name, bloom);
                    }

                    CodecUtil.CheckFooter(bloomIn);
                }
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, delegateFieldsProducer);
                throw;
            }
        }

        public override IEnumerator<string> GetEnumerator()
        {
            return delegateFieldsProducer.GetEnumerator();
        }

        public override void Dispose()
        {
            delegateFieldsProducer.Dispose();
        }

        public override Terms Terms(string field)
        {
            FuzzySet? filter = bloomsByFieldName.GetValueOrDefault(field);
            if (filter == null)
            {
                return delegateFieldsProducer.Terms(field);
            }
            else
            {
                Terms result = delegateFieldsProducer.Terms(field);
                if (result == null)
                {
                    return null;
                }

                return new BloomFilteredTerms(this, result, filter);
            }
        }

        public override int Size()
        {
            return delegateFieldsProducer.Count();
        }

        internal class BloomFilteredTerms : Terms
        {
            private Terms delegateTerms;
            private FuzzySet filter;
            public BloomFilteredTerms(BloomFilteredFieldsProducer pclass, Terms terms, FuzzySet filter)
            {
                this.pclass = pclass;
                this.delegateTerms = terms;
                this.filter = filter;
            }

            public override TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
            {
                return delegateTerms.Intersect(compiled, startTerm);
            }

            public override TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm, QueryTimeout queryTimeout)
            {
                return delegateTerms.Intersect(compiled, startTerm, queryTimeout);
            }

            public override TermsEnum GetEnumerator()
            {
                return new BloomFilteredTermsEnum(delegateTerms, filter);
            }

            public override long Size()
            {
                return delegateTerms.Size();
            }

            public override long GetSumTotalTermFreq()
            {
                return delegateTerms.GetSumTotalTermFreq();
            }

            public override long GetSumDocFreq()
            {
                return delegateTerms.GetSumDocFreq();
            }

            public override int GetDocCount()
            {
                return delegateTerms.GetDocCount();
            }

            public override bool HasFreqs()
            {
                return delegateTerms.HasFreqs();
            }

            public override bool HasOffsets()
            {
                return delegateTerms.HasOffsets();
            }

            public override bool HasPositions()
            {
                return delegateTerms.HasPositions();
            }

            public override bool HasPayloads()
            {
                return delegateTerms.HasPayloads();
            }

            public override BytesRef GetMin()
            {
                return delegateTerms.GetMin();
            }

            public override BytesRef GetMax()
            {
                return delegateTerms.GetMax();
            }

            private readonly BloomFilteredFieldsProducer pclass;
        }

        internal sealed class BloomFilteredTermsEnum : BaseTermsEnum
        {
            private Terms delegateTerms;
            private TermsEnum delegateTermsEnum;
            private readonly FuzzySet filter;
            public BloomFilteredTermsEnum(Terms delegateTerms, FuzzySet filter)
            {
                this.delegateTerms = delegateTerms;
                this.filter = filter;
            }

            internal void Reset(Terms delegateTerms)
            {
                this.delegateTerms = delegateTerms;
                this.delegateTermsEnum = null;
            }

            private TermsEnum Delegate()
            {
                if (delegateTermsEnum == null)
                {
                    /* pull the iterator only if we really need it -
                     * this can be a relatively heavy operation depending on the
                     * delegate postings format and they underlying directory
                     * (clone IndexInput) */
                    delegateTermsEnum = delegateTerms.GetEnumerator();
                }

                return delegateTermsEnum;
            }

            public override BytesRef Next()
            {
                return Delegate().Next();
            }

            public override IOBooleanSupplier PrepareSeekExact(BytesRef text)
            {
                // The magical fail-fast speed up that is the entire point of all of
                // this code - save a disk seek if there is a match on an in-memory
                // structure
                // that may occasionally give a false positive but guaranteed no false
                // negatives
                if (filter.Contains(text) == ContainsResult.NO)
                {
                    return null;
                }

                return Delegate().PrepareSeekExact(text);
            }

            public override bool SeekExact(BytesRef text)
            {
                // See #prepareSeekExact
                if (filter.Contains(text) == ContainsResult.NO)
                {
                    return false;
                }

                return Delegate().SeekExact(text);
            }

            public override TermsEnum.SeekStatus SeekCeil(BytesRef text)
            {
                return Delegate().SeekCeil(text);
            }

            public override void SeekExact(long ord)
            {
                Delegate().SeekExact(ord);
            }

            public override BytesRef Term()
            {
                return Delegate().Term();
            }

            public override long Ord()
            {
                return Delegate().Ord();
            }

            public override int DocFreq()
            {
                return Delegate().DocFreq();
            }

            public override long TotalTermFreq()
            {
                return Delegate().TotalTermFreq();
            }

            public override PostingsEnum Postings(PostingsEnum reuse, int flags)
            {
                return Delegate().Postings(reuse, flags);
            }

            public override ImpactsEnum Impacts(int flags)
            {
                return Delegate().Impacts(flags);
            }

            public override bool PreferSeekExact()
            {
                // Prefer seekExact() to seekCeil() when processing updates and deletes,
                // since seekExact() passes through the bloom filter.
                return true;
            }

            public override string ToString()
            {
                return GetType().GetSimpleName() + "(filter=" + filter.ToString() + ")";
            }
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            delegateFieldsProducer.CheckIntegrity(merge);
        }

        public override string ToString()
        {
            return GetType().GetSimpleName() + "(fields=" + bloomsByFieldName.Count + ",delegate=" + delegateFieldsProducer + ")";
        }
    }

    internal class BloomFilteredFieldsConsumer : FieldsConsumer
    {
        private FieldsConsumer delegateFieldsConsumer;
        private Dictionary<FieldInfo, FuzzySet> bloomFilters = new Dictionary<FieldInfo, FuzzySet>();
        private SegmentWriteState state;
        public BloomFilteredFieldsConsumer(FieldsConsumer fieldsConsumer, SegmentWriteState state, BloomFilteringPostingsFormat pclass)
        {
            this.pclass = pclass;
            this.delegateFieldsConsumer = fieldsConsumer;
            this.state = state;
        }

        public override void Write(Fields fields, NormsProducer norms)
        {
            // Delegate must write first: it may have opened files
            // on creating the class
            // (e.g. Lucene41PostingsConsumer), and write() will
            // close them; alternatively, if we delayed pulling
            // the fields consumer until here, we could do it
            // afterwards:
            delegateFieldsConsumer.Write(fields, norms);
            foreach (string field in fields)
            {
                Terms terms = fields.Terms(field);
                if (terms == null)
                {
                    continue;
                }

                FieldInfo fieldInfo = state.fieldInfos.FieldInfo(field);
                TermsEnum termsEnum = terms.GetEnumerator();
                FuzzySet bloomFilter = null;
                PostingsEnum postingsEnum = null;
                while (true)
                {
                    BytesRef term = termsEnum.Next();
                    if (term == null)
                    {
                        break;
                    }

                    if (bloomFilter == null)
                    {
                        bloomFilter = this.pclass.bloomFilterFactory.GetSetForField(state, fieldInfo);
                        if (bloomFilter == null)
                        {
                            // Field not bloom'd
                            break;
                        }

                        if (Asserts.Enabled && !(bloomFilters.ContainsKey(fieldInfo) == false))
                            throw new InvalidOperationException("bloomFilters.ContainsKey(fieldInfo)==false");
                        bloomFilters.Put(fieldInfo, bloomFilter);
                    }

                    // Make sure there's at least one doc for this term:
                    postingsEnum = termsEnum.Postings(postingsEnum, 0);
                    if (postingsEnum.NextDoc() != PostingsEnum.NO_MORE_DOCS)
                    {
                        bloomFilter.AddValue(term);
                    }
                }
            }
        }

        private bool closed;
        public override void Dispose()
        {
            if (closed)
            {
                return;
            }

            closed = true;
            delegateFieldsConsumer.Dispose();
            // Now we are done accumulating values for these fields
            IList<KeyValuePair<FieldInfo, FuzzySet>> nonSaturatedBlooms = new List<KeyValuePair<FieldInfo, FuzzySet>>();
            foreach (KeyValuePair<FieldInfo, FuzzySet> entry in bloomFilters.EntrySet())
            {
                FuzzySet bloomFilter = entry.GetValue();
                if (!this.pclass.bloomFilterFactory.IsSaturated(bloomFilter, entry.GetKey()))
                {
                    nonSaturatedBlooms.Add(entry);
                }
            }

            string bloomFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, BLOOM_EXTENSION);
            using (IndexOutput bloomOutput = state.directory.CreateOutput(bloomFileName, state.context))
            {
                CodecUtil.WriteIndexHeader(bloomOutput, BLOOM_CODEC_NAME, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                // remember the name of the postings format we will delegate to
                bloomOutput.WriteString(this.pclass.delegatePostingsFormat.GetName());
                // First field in the output file is the number of fields+blooms saved
                bloomOutput.WriteInt(nonSaturatedBlooms.Count);
                foreach (KeyValuePair<FieldInfo, FuzzySet> entry in nonSaturatedBlooms)
                {
                    FieldInfo fieldInfo = entry.GetKey();
                    FuzzySet bloomFilter = entry.GetValue();
                    bloomOutput.WriteInt(fieldInfo.number);
                    SaveAppropriatelySizedBloomFilter(bloomOutput, bloomFilter, fieldInfo);
                }

                CodecUtil.WriteFooter(bloomOutput);
            }

            // We are done with large bitsets so no need to keep them hanging around
            bloomFilters.Clear();
        }

        private void SaveAppropriatelySizedBloomFilter(IndexOutput bloomOutput, FuzzySet bloomFilter, FieldInfo fieldInfo)
        {
            FuzzySet rightSizedSet = this.pclass.bloomFilterFactory.Downsize(fieldInfo, bloomFilter);
            if (rightSizedSet == null)
            {
                rightSizedSet = bloomFilter;
            }

            rightSizedSet.Serialize(bloomOutput);
        }

        private readonly BloomFilteringPostingsFormat pclass;
    }

    public override string ToString()
    {
        return "BloomFilteringPostingsFormat(" + delegatePostingsFormat + ")";
    }
}
