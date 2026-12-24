using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using static Lucene.Index.IndexWriterConfig;

namespace Lucene.Misc.Index;

/// <summary>
/// Split an index based on a <see cref="Query"/>.
/// </summary>
public class PKIndexSplitter
{
    private readonly Query docsInFirstIndex;
    private readonly Directory input;
    private readonly Directory dir1;
    private readonly Directory dir2;
    private readonly IndexWriterConfig config1;
    private readonly IndexWriterConfig config2;
    /// <summary>
    /// Split an index based on a <see cref="Query"/>. All documents that match the query are sent to dir1,
    /// remaining ones to dir2.
    /// </summary>
    public PKIndexSplitter(Directory input, Directory dir1, Directory dir2, Query docsInFirstIndex) : this(input, dir1, dir2, docsInFirstIndex, NewDefaultConfig(), NewDefaultConfig())
    {
    }

    private static IndexWriterConfig NewDefaultConfig()
    {
        return new IndexWriterConfig(null).SetOpenMode(OpenMode.CREATE);
    }

    public PKIndexSplitter(Directory input, Directory dir1, Directory dir2, Query docsInFirstIndex, IndexWriterConfig config1, IndexWriterConfig config2)
    {
        this.input = input;
        this.dir1 = dir1;
        this.dir2 = dir2;
        this.docsInFirstIndex = docsInFirstIndex;
        this.config1 = config1;
        this.config2 = config2;
    }

    /// <summary>
    /// Split an index based on a given primary key term and a 'middle' term. If the middle term is
    /// present, it's sent to dir2.
    /// </summary>
    public PKIndexSplitter(Directory input, Directory dir1, Directory dir2, Term midTerm) : this(input, dir1, dir2, new TermRangeQuery(midTerm.Field(), null, midTerm.Bytes(), true, false))
    {
    }

    public PKIndexSplitter(Directory input, Directory dir1, Directory dir2, Term midTerm, IndexWriterConfig config1, IndexWriterConfig config2) : this(input, dir1, dir2, new TermRangeQuery(midTerm.Field(), null, midTerm.Bytes(), true, false), config1, config2)
    {
    }

    public virtual void Split()
    {
        using (DirectoryReader reader = DirectoryReader.Open(input))
        {
            // pass an individual config in here since one config can not be reused!
            CreateIndex(config1, dir1, reader, docsInFirstIndex, false);
            CreateIndex(config2, dir2, reader, docsInFirstIndex, true);
        }
    }

    private void CreateIndex(IndexWriterConfig config, Directory target, DirectoryReader reader, Query preserveFilter, bool negateFilter)
    {
        using (IndexWriter w = new IndexWriter(target, config))
        {
            IndexSearcher searcher = new IndexSearcher(reader);
            searcher.SetQueryCache(null);
            preserveFilter = searcher.Rewrite(preserveFilter);
            Weight preserveWeight = searcher.CreateWeight(preserveFilter, ScoreMode.COMPLETE_NO_SCORES, 1);
            IList<LeafReaderContext> leaves = reader.Leaves();
            CodecReader[] subReaders = new CodecReader[leaves.Count];
            int i = 0;
            foreach (LeafReaderContext ctx in leaves)
            {
                subReaders[i++] = new DocumentFilteredLeafIndexReader(ctx, preserveWeight, negateFilter);
            }

            w.AddIndexes(subReaders);
        }
    }

    private class DocumentFilteredLeafIndexReader : FilterCodecReader
    {
        internal readonly Bits liveDocs;
        internal readonly int numDocs;
        public DocumentFilteredLeafIndexReader(LeafReaderContext context, Weight preserveWeight, bool negateFilter) : base((CodecReader)context.Reader())
        {
            int maxDoc = @in.MaxDoc();
            FixedBitSet bits = new FixedBitSet(maxDoc);
            // ignore livedocs here, as we filter them later:
            Scorer preserveScorer = preserveWeight.Scorer(context);
            if (preserveScorer != null)
            {
                bits.Or(preserveScorer.GetEnumerator());
            }

            if (negateFilter)
            {
                bits.Flip(0, maxDoc);
            }

            if (@in.HasDeletions())
            {
                Bits oldLiveDocs = @in.GetLiveDocs();
                if (Asserts.Enabled && !(oldLiveDocs != null))
                    throw new InvalidOperationException("oldLiveDocs!=null");
                // the cost is not useful here
                DocIdSetIterator it = new BitSetIterator(bits, 0L);
                for (int i = it.NextDoc(); i != DocIdSetIterator.NO_MORE_DOCS; i = it.NextDoc())
                {
                    if (!oldLiveDocs[i])
                    {
                        // we can safely modify the current bit, as the iterator already stepped over it:
                        bits.Clear(i);
                    }
                }
            }

            this.liveDocs = bits;
            this.numDocs = bits.Cardinality();
        }

        public override int NumDocs()
        {
            return numDocs;
        }

        public override Bits GetLiveDocs()
        {
            return liveDocs;
        }

        public override CacheHelper GetCoreCacheHelper()
        {
            return @in.GetCoreCacheHelper();
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }
    }
}
