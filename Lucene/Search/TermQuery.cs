using Lucene.Index;
using Lucene.Search.Similarities;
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

namespace Lucene.Search;
public class TermQuery : Query
{
    private readonly Term term;
    private readonly TermStates perReaderTermState;
    internal sealed class TermWeight : Weight
    {
        private readonly Similarity similarity;
        private readonly Similarity.SimScorer simScorer;
        private readonly TermStates termStates;
        private readonly ScoreMode scoreMode;
        public TermWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost, TermStates termStates, TermQuery pclass) : base(pclass)
        {
            this.pclass = pclass;
            if (scoreMode.NeedsScores() && termStates == null)
            {
                throw new InvalidOperationException("termStates are required when scores are needed");
            }

            this.scoreMode = scoreMode;
            this.termStates = termStates;
            this.similarity = searcher.GetSimilarity();
            FieldStats fieldStats;
            TermStats termStats;
            if (scoreMode.NeedsScores())
            {
                fieldStats = searcher.FieldStats(this.pclass.term.Field());
                termStats = termStates.DocFreq() > 0 ? searcher.TermStats(this.pclass.term, termStates.DocFreq(), termStates.TotalTermFreq()) : null;
            }
            else
            {
                // we do not need the actual stats, use fake stats with docFreq=maxDoc=ttf=1
                fieldStats = new FieldStats(this.pclass.term.Field(), 1, 1, 1, 1);
                termStats = new TermStats(this.pclass.term.Bytes(), 1, 1);
            }

            if (termStats == null)
            {
                // term doesn't exist in any segment, we won't use similarity at all
                this.simScorer = null;
            }
            else
            {
                // Assigning a dummy simScorer in case score is not needed to avoid unnecessary float[]
                // allocations in case default BM25Scorer is used.
                // See: https://github.com/apache/lucene/issues/12297
                if (scoreMode.NeedsScores())
                {
                    this.simScorer = similarity.Scorer(boost, fieldStats, termStats);
                }
                else
                {
                    // Assigning a dummy scorer as this is not expected to be called since scores are not
                    // needed.
                    this.simScorer = new AnonymousLuceneSearchSimilaritiesSimilaritySimScorer();
                }
            }
        }

        private sealed class AnonymousLuceneSearchSimilaritiesSimilaritySimScorer : Similarity.SimScorer
        {
            public override float Score(float freq, long norm)
            {
                return 0F;
            }
        }

        public override Matches Matches(LeafReaderContext context, int doc)
        {
            Lucene.Index.TermsEnum te = GetTermsEnum(context);
            if (te == null)
            {
                return null;
            }

            return MatchesUtils.ForField(this.pclass.term.Field(), (() =>
            {
                PostingsEnum pe = te.Postings(null, PostingsEnum.OFFSETS);
                if (pe.Advance(doc) != doc)
                {
                    return null;
                }

                return new TermMatchesIterator(GetQuery(), pe);
            }));
        }

        public override string ToString()
        {
            return "weight(" + this + ")";
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            if (!(termStates == null || termStates.WasBuiltFor(ReaderUtil.GetTopLevelContext(context))))
                throw new InvalidOperationException("The top-reader used to create Weight is not the same as the current reader's top-reader (" + ReaderUtil.GetTopLevelContext(context));
            IOSupplier<TermState> stateSupplier = termStates[context];
            if (stateSupplier == null)
            {
                return null;
            }

            return new AnonymousScorerSupplier(this, stateSupplier, context);
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            private Lucene.Index.TermsEnum termsEnum;
            private bool topLevelScoringClause = false;
            private Lucene.Index.TermsEnum GetTermsEnum()
            {
                if (termsEnum == null)
                {
                    TermState state = stateSupplier();
                    if (state == null)
                    {
                        return null;
                    }

                    termsEnum = context.Reader().Terms(this.pclass.pclass.term.Field()).GetEnumerator();
                    termsEnum.SeekExact(this.pclass.pclass.term.Bytes(), state);
                }

                return termsEnum;
            }

            public override Scorer Get(long leadCost)
            {
                Lucene.Index.TermsEnum termsEnum = GetTermsEnum();
                if (termsEnum == null)
                {
                    return new ConstantScoreScorer(0F, this.pclass.scoreMode, DocIdSetIterator.Empty());
                }

                NumericDocValues norms = null;
                if (this.pclass.scoreMode.NeedsScores())
                {
                    norms = context.Reader().GetNormValues(this.pclass.pclass.term.Field());
                }

                if (this.pclass.scoreMode == ScoreMode.TOP_SCORES)
                {
                    return new TermScorer(termsEnum.Impacts(PostingsEnum.FREQS), this.pclass.simScorer, norms, topLevelScoringClause);
                }
                else
                {
                    int flags = this.pclass.scoreMode.NeedsScores() ? PostingsEnum.FREQS : PostingsEnum.NONE;
                    return new TermScorer(termsEnum.Postings(null, flags), this.pclass.simScorer, norms);
                }
            }

            public override BulkScorer BulkScorer()
            {
                if (this.pclass.scoreMode.NeedsScores() == false)
                {
                    DocIdSetIterator iterator = Get(long.MaxValue).GetEnumerator();
                    int maxDoc = context.Reader().MaxDoc();
                    return ConstantScoreScorerSupplier.FromIterator(iterator, 0F, this.pclass.scoreMode, maxDoc).BulkScorer();
                }

                return new BatchScoreBulkScorer(Get(long.MaxValue));
            }

            public override long Cost()
            {
                try
                {
                    Lucene.Index.TermsEnum te = GetTermsEnum();
                    return te == null ? 0 : te.DocFreq();
                }
                catch (System.IO.IOException e)
                {
                    throw new System.IO.IOException(nameof(IOException), e);
                }
            }

            public override void SetTopLevelScoringClause()
            {
                topLevelScoringClause = true;
            }

            private readonly TermWeight pclass;
            private readonly IOSupplier<TermState> stateSupplier;
            private readonly LeafReaderContext context;
            public AnonymousScorerSupplier(TermWeight pclass, IOSupplier<TermState> stateSupplier, LeafReaderContext context)
            {
                this.pclass = pclass;
                this.stateSupplier = stateSupplier;
                this.context = context;
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        /// <summary>
        /// Returns a {@link TermsEnum} positioned at this weights Term or null if the term does not
        /// exist in the given context
        /// </summary>
        private Lucene.Index.TermsEnum GetTermsEnum(LeafReaderContext context)
        {
            if (!(termStates != null))
                throw new InvalidOperationException("termStates!=null");
            if (!(termStates.WasBuiltFor(ReaderUtil.GetTopLevelContext(context))))
                throw new InvalidOperationException("The top-reader used to create Weight is not the same as the current reader's top-reader (" + ReaderUtil.GetTopLevelContext(context));
            IOSupplier<TermState> supplier = termStates[context];
            TermState state = supplier == null ? null : supplier();
            if (state == null)
            {
                // term is not present in that reader
                if (!(TermNotInReader(context.Reader(), this.pclass.term)))
                    throw new InvalidOperationException("no termstate found but term exists in reader term=" + this.pclass.term);
                return null;
            }

            Lucene.Index.TermsEnum termsEnum = context.Reader().Terms(this.pclass.term.Field()).GetEnumerator();
            termsEnum.SeekExact(this.pclass.term.Bytes(), state);
            return termsEnum;
        }

        private bool TermNotInReader(LeafReader reader, Term term)
        {
            // only called from assert
            // System.out.println("TQ.termNotInReader reader=" + reader + " term=" +
            // field + ":" + bytes.utf8ToString());
            return reader.DocFreq(term) == 0;
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            Scorer scorer = Scorer(context);
            if (scorer != null)
            {
                int newDoc = scorer.GetEnumerator().Advance(doc);
                if (newDoc == doc)
                {
                    float freq = ((TermScorer)(scorer)).Freq();
                    NumericDocValues norms = context.Reader().GetNormValues(this.pclass.term.Field());
                    long norm = 1L;
                    if (norms != null && norms.AdvanceExact(doc))
                    {
                        norm = norms.LongValue();
                    }

                    Explanation freqExplanation = Explanation.Match(freq, "freq, occurrences of term within document");
                    Explanation scoreExplanation = simScorer.Explain(freqExplanation, norm);
                    return Explanation.Match(scoreExplanation.GetValue(), "weight(" + GetQuery() + " in " + doc + ") [" + similarity.GetType().GetSimpleName() + "], result of:", scoreExplanation);
                }
            }

            return Explanation.NoMatch("no matching term");
        }

        public override int Count(LeafReaderContext context)
        {
            if (context.Reader().HasDeletions() == false)
            {
                Lucene.Index.TermsEnum termsEnum = GetTermsEnum(context);
                // termsEnum is not null if term state is available
                if (termsEnum != null)
                {
                    return termsEnum.DocFreq();
                }
                else
                {
                    // the term cannot be found in the dictionary so the count is 0
                    return 0;
                }
            }
            else
            {
                return base.Count(context);
            }
        }

        private readonly TermQuery pclass;
    }

    /// <summary>
    /// Constructs a query for the term <code>t</code>.
    /// </summary>
    public TermQuery(Term t)
    {
        term = Objects.RequireNonNull(t);
        perReaderTermState = null;
    }

    /// <summary>
    /// Expert: constructs a TermQuery that will use the provided docFreq instead of looking up the
    /// docFreq against the searcher.
    /// </summary>
    public TermQuery(Term t, TermStates states)
    {
        if (!(states != null))
            throw new InvalidOperationException("states!=null");
        term = Objects.RequireNonNull(t);
        perReaderTermState = Objects.RequireNonNull(states);
    }

    /// <summary>
    /// Returns the term of this query.
    /// </summary>
    public virtual Term GetTerm()
    {
        return term;
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        IndexReaderContext context = searcher.GetTopReaderContext();
        TermStates termState;
        if (perReaderTermState == null || perReaderTermState.WasBuiltFor(context) == false)
        {
            termState = TermStates.Build(searcher, term, scoreMode.NeedsScores());
        }
        else
        {
            // PRTS was pre-build for this IS
            termState = this.perReaderTermState;
        }

        return new TermWeight(searcher, scoreMode, boost, termState, this);
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(term.Field()))
        {
            visitor.ConsumeTerms(this, term);
        }
    }

    /// <summary>
    /// Prints a user-readable version of this query.
    /// </summary>
    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        if (!term.Field().Equals(field))
        {
            buffer.Append(term.Field());
            buffer.Append(":");
        }

        buffer.Append(term.Text());
        return buffer.ToString();
    }

    /// <summary>
    /// Returns the {@link TermStates} passed to the constructor, or null if it was not passed.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public virtual TermStates GetTermStates()
    {
        return perReaderTermState;
    }

    /// <summary>
    /// Returns true iff <code>other</code> is equal to <code>this</code>.
    /// </summary>
    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((TermQuery)(other));
    }

    private bool EqualsTo(TermQuery other)
    {
        return Objects.Equals(term, other.term) && Objects.Equals(perReaderTermState, other.perReaderTermState);
    }

    public override int GetHashCode()
    {
        return ClassHash() ^ term.GetHashCode() ^ Objects.GetHashCode(perReaderTermState);
    }
}