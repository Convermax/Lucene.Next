using Lucene.Search;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// This <see cref="MergePolicy"/> allows to carry over soft deleted documents across merges. The policy
/// wraps the merge reader and marks documents as "live" that have a value in the soft delete field
/// and match the provided query. This allows for instance to keep documents alive based on time or
/// any other constraint in the index. The main purpose for this merge policy is to implement
/// retention policies for document modification to vanish in the index. Using this merge policy
/// allows to control when soft deletes are claimed by merges.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class SoftDeletesRetentionMergePolicy : OneMergeWrappingMergePolicy
{
    private readonly string field;
    private readonly Func<Query> retentionQuerySupplier;
    /// <summary>
    /// Creates a new <see cref="Lucene.Index.SoftDeletesRetentionMergePolicy"/>
    /// </summary>
    /// <param name="field">the soft deletes field</param>
    /// <param name="retentionQuerySupplier">a query supplier for the retention query</param>
    /// <param name="in">the wrapped MergePolicy</param>
    public SoftDeletesRetentionMergePolicy(string field, Func<Query> retentionQuerySupplier, MergePolicy @in) : base(@in, (toWrap) => new AnonymousFilterOneMerge(field, retentionQuerySupplier, toWrap))
    {
        Objects.RequireNonNull(field, "field must not be null");
        Objects.RequireNonNull(retentionQuerySupplier, "retentionQuerySupplier must not be null");
        this.field = field;
        this.retentionQuerySupplier = retentionQuerySupplier;
    }

    private sealed class AnonymousFilterOneMerge : MergePolicy.FilterOneMerge
    {
        public override CodecReader WrapForMerge(CodecReader reader)
        {
            CodecReader wrapped = toWrap.WrapForMerge(reader);
            Bits liveDocs = reader.GetLiveDocs();
            if (liveDocs == null)
            {
                // no deletes - just keep going
                return wrapped;
            }

            return ApplyRetentionQuery(field, retentionQuerySupplier.Get(), wrapped);
        }

        private readonly string field;
        private readonly Func<Query> retentionQuerySupplier;
        private readonly OneMerge toWrap;

        public AnonymousFilterOneMerge(string field, Func<Query> retentionQuerySupplier, OneMerge toWrap) : base(toWrap)
        {
            this.field = field;
            this.retentionQuerySupplier = retentionQuerySupplier;
            this.toWrap = toWrap;
        }
    }

    public override bool KeepFullyDeletedSegment(IOSupplier<CodecReader> readerIOSupplier)
    {
        CodecReader reader = readerIOSupplier();
        /* we only need a single hit to keep it no need for soft deletes to be checked*/
        Scorer scorer = GetScorer(retentionQuerySupplier.Get(), FilterCodecReader.WrapLiveDocs(reader, null, reader.MaxDoc()));
        if (scorer != null)
        {
            DocIdSetIterator iterator = scorer.GetEnumerator();
            bool atLeastOneHit = iterator.NextDoc() != DocIdSetIterator.NO_MORE_DOCS;
            return atLeastOneHit;
        }

        return base.KeepFullyDeletedSegment(readerIOSupplier);
    }

    // pkg private for testing
    internal static CodecReader ApplyRetentionQuery(string softDeleteField, Query retentionQuery, CodecReader reader)
    {
        Bits liveDocs = reader.GetLiveDocs();
        if (liveDocs == null)
        {
            // no deletes - just keep going
            return reader;
        }

        CodecReader wrappedReader = FilterCodecReader.WrapLiveDocs(reader, new AnonymousBits(liveDocs), reader.MaxDoc() - reader.NumDocs());
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        builder.Add(new FieldExistsQuery(softDeleteField), BooleanClause.Occur.FILTER);
        builder.Add(retentionQuery, BooleanClause.Occur.FILTER);
        Scorer scorer = GetScorer(builder.Build(), wrappedReader);
        if (scorer != null)
        {
            FixedBitSet cloneLiveDocs = FixedBitSet.CopyOf(liveDocs);
            DocIdSetIterator iterator = scorer.GetEnumerator();
            int numExtraLiveDocs = 0;
            while (iterator.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            {
                if (cloneLiveDocs.GetAndSet(iterator.DocID()) == false)
                {
                    // if we bring one back to live we need to account for it
                    numExtraLiveDocs++;
                }
            }

            if (Asserts.Enabled && !(reader.NumDocs() + numExtraLiveDocs <= reader.MaxDoc()))
                throw new InvalidOperationException("numDocs: " + reader.NumDocs() + " numExtraLiveDocs: " + numExtraLiveDocs + " maxDoc: " + reader.MaxDoc());
            return FilterCodecReader.WrapLiveDocs(reader, cloneLiveDocs, reader.NumDocs() + numExtraLiveDocs);
        }
        else
        {
            return reader;
        }
    }

    private sealed class AnonymousBits : Bits
    {
        private Bits liveDocs;

        public AnonymousBits(Bits liveDocs)
        {
            this.liveDocs = liveDocs;
        }

        public bool Get(int index)
        {
            return liveDocs[index] == false;
        }

        public int Length()
        {
            return liveDocs.Length();
        }
    }

    private static Scorer GetScorer(Query query, CodecReader reader)
    {
        IndexSearcher s = new IndexSearcher(reader);
        s.SetQueryCache(null);
        Weight weight = s.CreateWeight(s.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1.0F);
        return weight.Scorer(reader.GetContext());
    }

    public override int NumDeletesToMerge(SegmentCommitInfo info, int delCount, IOSupplier<CodecReader> readerSupplier)
    {
        int numDeletesToMerge = base.NumDeletesToMerge(info, delCount, readerSupplier);
        if (numDeletesToMerge != 0 && info.GetSoftDelCount() > 0)
        {
            CodecReader reader = readerSupplier();
            if (reader.GetLiveDocs() != null)
            {
                BooleanQuery.Builder builder = new BooleanQuery.Builder();
                builder.Add(new FieldExistsQuery(field), BooleanClause.Occur.FILTER);
                builder.Add(retentionQuerySupplier.Get(), BooleanClause.Occur.FILTER);
                Scorer scorer = GetScorer(builder.Build(), FilterCodecReader.WrapLiveDocs(reader, null, reader.MaxDoc()));
                if (scorer != null)
                {
                    DocIdSetIterator iterator = scorer.GetEnumerator();
                    Bits liveDocs = reader.GetLiveDocs();
                    int numDeletedDocs = reader.NumDeletedDocs();
                    while (iterator.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        if (liveDocs[iterator.DocID()] == false)
                        {
                            numDeletedDocs--;
                        }
                    }

                    return numDeletedDocs;
                }
            }
        }

        if (Asserts.Enabled && !(numDeletesToMerge >= 0))
            throw new InvalidOperationException("numDeletesToMerge: " + numDeletesToMerge);
        if (Asserts.Enabled && !(numDeletesToMerge <= info.info.MaxDoc()))
            throw new InvalidOperationException("numDeletesToMerge: " + numDeletesToMerge + " maxDoc:" + info.info.MaxDoc());
        return numDeletesToMerge;
    }
}
