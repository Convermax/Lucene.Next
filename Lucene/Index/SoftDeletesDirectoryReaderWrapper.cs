using Lucene.Search;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// This reader filters out documents that have a doc-values value in the given field and treats
/// these documents as soft-deleted. Hard deleted documents will also be filtered out in the live
/// docs of this reader.
/// </summary>
/// <seealso cref="IndexWriterConfig.SetSoftDeletesField(string)"/>
/// <remarks>See <c>IndexWriter.SoftUpdateDocument(Term, IEnumerable{IndexableField}, Field[])</c></remarks>
/// <seealso cref="SoftDeletesRetentionMergePolicy"/>
public sealed class SoftDeletesDirectoryReaderWrapper : FilterDirectoryReader
{
    private readonly string field;
    private readonly ICacheHelper readerCacheHelper;
    /// <summary>
    /// Creates a new soft deletes wrapper.
    /// </summary>
    /// <param name = "in">the incoming directory reader</param>
    /// <param name = "field">the soft deletes field</param>
    public SoftDeletesDirectoryReaderWrapper(DirectoryReader @in, string field) : this(@in, new SoftDeletesSubReaderWrapper(Collections.EmptyMap<CacheKey, LeafReader>(), field))
    {
    }

    private SoftDeletesDirectoryReaderWrapper(DirectoryReader @in, SoftDeletesSubReaderWrapper wrapper) : base(@in, wrapper)
    {
        this.field = wrapper.field;
        readerCacheHelper = @in.GetReaderCacheHelper() == null ? null : new DelegatingCacheHelper(@in.GetReaderCacheHelper());
    }

    protected override DirectoryReader DoWrapDirectoryReader(DirectoryReader @in)
    {
        Dictionary<IndexReader.CacheKey, LeafReader> readerCache = new Dictionary<IndexReader.CacheKey, LeafReader>();
        foreach (LeafReader reader in GetSequentialSubReaders())
        {
            // we try to reuse the live docs instances here if the reader cache key didn't change
            if (reader is SoftDeletesFilterLeafReader sdflr && reader.GetReaderCacheHelper() != null)
            {
                readerCache.Put(sdflr.reader.GetReaderCacheHelper().GetKey(), reader);
            }
            else if (reader is SoftDeletesFilterCodecReader sdfcr && reader.GetReaderCacheHelper() != null)
            {
                readerCache.Put(sdfcr.reader.GetReaderCacheHelper().GetKey(), reader);
            }
        }

        return new SoftDeletesDirectoryReaderWrapper(@in, new SoftDeletesSubReaderWrapper(readerCache, field));
    }

    public override ICacheHelper GetReaderCacheHelper()
    {
        return readerCacheHelper;
    }

    private class SoftDeletesSubReaderWrapper : FilterDirectoryReader.SubReaderWrapper
    {
        private readonly IDictionary<IndexReader.CacheKey, LeafReader> mapping;
        internal readonly string field;
        public SoftDeletesSubReaderWrapper(IDictionary<IndexReader.CacheKey, LeafReader> oldReadersCache, string field)
        {
            Objects.RequireNonNull(field, "Field must not be null");
            if (Asserts.Enabled && !(oldReadersCache != null))
                throw new InvalidOperationException("oldReadersCache!=null");
            this.mapping = oldReadersCache;
            this.field = field;
        }

        public override LeafReader[] Wrap(IReadOnlyList<LeafReader> readers)
        {
            IList<LeafReader> wrapped = new List<LeafReader>(readers.Count);
            foreach (LeafReader reader in readers)
            {
                LeafReader wrap = Wrap(reader);
                if (Asserts.Enabled && !(wrap != null))
                    throw new InvalidOperationException("wrap!=null");
                if (wrap.NumDocs() != 0)
                {
                    wrapped.Add(wrap);
                }
            }

            return wrapped.ToArray();
        }

        public override LeafReader Wrap(LeafReader reader)
        {
            ICacheHelper readerCacheHelper = reader.GetReaderCacheHelper();
            if (readerCacheHelper != null && mapping.ContainsKey(readerCacheHelper.GetKey()))
            {
                // if the reader cache helper didn't change and we have it in the cache don't bother
                // creating a new one
                return mapping.GetOrDefault(readerCacheHelper.GetKey(), null);
            }

            try
            {
                return SoftDeletesDirectoryReaderWrapper.Wrap(reader, field);
            }
            catch (IOException e)
            {
                throw new IOException(nameof(IOException), e);
            }
        }
    }

    internal static LeafReader Wrap(LeafReader reader, string field)
    {
        DocIdSetIterator iterator = FieldExistsQuery.GetDocValuesDocIdSetIterator(field, reader);
        if (iterator == null)
        {
            return reader;
        }

        IBits liveDocs = reader.GetLiveDocs();
        FixedBitSet bits;
        if (liveDocs != null)
        {
            bits = FixedBitSet.CopyOf(liveDocs);
        }
        else
        {
            bits = new FixedBitSet(reader.MaxDoc());
            bits.Set(0, reader.MaxDoc());
        }

        int numSoftDeletes = PendingSoftDeletes.ApplySoftDeletes(iterator, bits);
        if (numSoftDeletes == 0)
        {
            return reader;
        }

        int numDeletes = reader.NumDeletedDocs() + numSoftDeletes;
        int numDocs = reader.MaxDoc() - numDeletes;
        if (Asserts.Enabled && !AssertDocCounts(numDocs, numSoftDeletes, reader))
            throw new InvalidOperationException("AssertDocCounts(numDocs,numSoftDeletes,reader)");
        return reader is CodecReader ? new SoftDeletesFilterCodecReader((CodecReader)reader, bits, numDocs) : new SoftDeletesFilterLeafReader(reader, bits, numDocs);
    }

    private static bool AssertDocCounts(int expectedNumDocs, int numSoftDeletes, LeafReader reader)
    {
        if (reader is SegmentReader segmentReader)
        {
            SegmentCommitInfo segmentInfo = segmentReader.GetSegmentInfo();
            if (segmentReader.isNRT == false)
            {
                int numDocs = segmentInfo.info.MaxDoc() - segmentInfo.GetSoftDelCount() - segmentInfo.GetDelCount();
                if (Asserts.Enabled && !(numDocs == expectedNumDocs))
                    throw new InvalidOperationException("numDocs: " + numDocs + " expected: " + expectedNumDocs + " maxDoc: " + segmentInfo.info.MaxDoc() + " getDelCount: " + segmentInfo.GetDelCount() + " getSoftDelCount: " + segmentInfo.GetSoftDelCount() + " numSoftDeletes: " + numSoftDeletes + " reader.numDeletedDocs(): " + reader.NumDeletedDocs());
            } // in the NRT case we don't have accurate numbers for getDelCount and getSoftDelCount since
              // they might not be
              // flushed to disk when this reader is opened. We don't necessarily flush deleted doc on
              // reopen but
              // we do for docValues.
        }

        return true;
    }

    internal sealed class SoftDeletesFilterLeafReader : FilterLeafReader
    {
        internal readonly LeafReader reader;
        private readonly FixedBitSet bits;
        private readonly int numDocs;
        private readonly ICacheHelper readerCacheHelper;
        internal SoftDeletesFilterLeafReader(LeafReader reader, FixedBitSet bits, int numDocs) : base(reader)
        {
            this.reader = reader;
            this.bits = bits;
            this.numDocs = numDocs;
            this.readerCacheHelper = reader.GetReaderCacheHelper() == null ? null : new DelegatingCacheHelper(reader.GetReaderCacheHelper());
        }

        public override IBits GetLiveDocs()
        {
            return bits;
        }

        public override int NumDocs()
        {
            return numDocs;
        }

        public override ICacheHelper GetCoreCacheHelper()
        {
            return reader.GetCoreCacheHelper();
        }

        public override ICacheHelper GetReaderCacheHelper()
        {
            return readerCacheHelper;
        }
    }

    internal sealed class SoftDeletesFilterCodecReader : FilterCodecReader
    {
        internal readonly LeafReader reader;
        private readonly FixedBitSet bits;
        private readonly int numDocs;
        private readonly ICacheHelper readerCacheHelper;
        internal SoftDeletesFilterCodecReader(CodecReader reader, FixedBitSet bits, int numDocs) : base(reader)
        {
            this.reader = reader;
            this.bits = bits;
            this.numDocs = numDocs;
            this.readerCacheHelper = reader.GetReaderCacheHelper() == null ? null : new DelegatingCacheHelper(reader.GetReaderCacheHelper());
        }

        public override IBits GetLiveDocs()
        {
            return bits;
        }

        public override int NumDocs()
        {
            return numDocs;
        }

        public override ICacheHelper GetCoreCacheHelper()
        {
            return reader.GetCoreCacheHelper();
        }

        public override ICacheHelper GetReaderCacheHelper()
        {
            return readerCacheHelper;
        }
    }
}
