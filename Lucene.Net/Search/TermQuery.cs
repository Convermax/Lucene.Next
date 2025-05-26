using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search.Similarities;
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

namespace Org.Apache.Lucene.Search;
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
        public TermWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost, TermStates termStates) : base(this)
        {
            if (scoreMode.NeedsScores() && termStates == null)
            {
                throw new InvalidOperationException("termStates are required when scores are needed");
            }

            this.scoreMode = scoreMode;
            this.termStates = termStates;
            this.similarity = searcher.GetSimilarity();
            CollectionStatistics collectionStats;
            TermStatistics termStats;
            if (scoreMode.NeedsScores())
            {
                collectionStats = searcher.CollectionStatistics(this.pclass.term.Field());
                termStats = termStates.DocFreq() > 0 ? searcher.TermStatistics(this.pclass.term, termStates.DocFreq(), termStates.TotalTermFreq()) : null;
            }
            else
            {
                // we do not need the actual stats, use fake stats with docFreq=maxDoc=ttf=1
                collectionStats = new CollectionStatistics(this.pclass.term.Field(), 1, 1, 1, 1);
                termStats = new TermStatistics(this.pclass.term.Bytes(), 1, 1);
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
                    this.simScorer = similarity.Scorer(boost, collectionStats, termStats);
                }
                else
                {
                    // Assigning a dummy scorer as this is not expected to be called since scores are not
                    // needed.
                    this.simScorer = new AnonymousOrgApacheLuceneSearchSimilaritiesSimilaritySimScorer();
                }
            }
        }

        private sealed class AnonymousOrgApacheLuceneSearchSimilaritiesSimilaritySimScorer : Similarity.SimScorer
        {
            public override float Score(float freq, long norm)
            {
                return 0F;
            }
        }

        public override Matches Matches(LeafReaderContext context, int doc)
        {
            Org.Apache.Lucene.Index.TermsEnum te = GetTermsEnum(context);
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
                Debug.Fail("The top-reader used to create Weight is not the same as the current reader's top-reader (" + ReaderUtil.GetTopLevelContext(context));
            IOSupplier<TermState> stateSupplier = termStates[context];
            if (stateSupplier == null)
            {
                return null;
            }

            return new AnonymousScorerSupplier(this, stateSupplier, context);
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            private Org.Apache.Lucene.Index.TermsEnum termsEnum;
            private bool topLevelScoringClause = false;
            private Org.Apache.Lucene.Index.TermsEnum GetTermsEnum()
            {
                if (termsEnum == null)
                {
                    TermState state = stateSupplier.Get();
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
                Org.Apache.Lucene.Index.TermsEnum termsEnum = GetTermsEnum();
                if (termsEnum == null)
                {
                    return new ConstantScoreScorer(0F, this.pclass.scoreMode, DocIdSetIterator.Empty());
                }

                LeafSimScorer scorer = new LeafSimScorer(this.pclass.simScorer, context.Reader(), this.pclass.pclass.term.Field(), this.pclass.scoreMode.NeedsScores());
                if (this.pclass.scoreMode == ScoreMode.TOP_SCORES)
                {
                    return new TermScorer(this, termsEnum.Impacts(PostingsEnum.FREQS), scorer, topLevelScoringClause);
                }
                else
                {
                    return new TermScorer(termsEnum.Postings(null, this.pclass.scoreMode.NeedsScores() ? PostingsEnum.FREQS : PostingsEnum.NONE), scorer);
                }
            }

            public override long Cost()
            {
                try
                {
                    Org.Apache.Lucene.Index.TermsEnum te = GetTermsEnum();
                    return te == null ? 0 : te.DocFreq();
                }
                catch (System.IO.IOException e)
                {
                    throw new System.IO.IOException(e);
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
        private Org.Apache.Lucene.Index.TermsEnum GetTermsEnum(LeafReaderContext context)
        {
            if (!(termStates != null))
                Debug.Fail("termStates!=null");
            if (!(termStates.WasBuiltFor(ReaderUtil.GetTopLevelContext(context))))
                Debug.Fail("The top-reader used to create Weight is not the same as the current reader's top-reader (" + ReaderUtil.GetTopLevelContext(context));
            IOSupplier<TermState> supplier = termStates[context];
            TermState state = supplier == null ? null : supplier.Get();
            if (state == null)
            {
                // term is not present in that reader
                if (!(TermNotInReader(context.Reader(), this.pclass.term)))
                    Debug.Fail("no termstate found but term exists in reader term=" + this.pclass.term);
                return null;
            }

            Org.Apache.Lucene.Index.TermsEnum termsEnum = context.Reader().Terms(this.pclass.term.Field()).GetEnumerator();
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
                    LeafSimScorer docScorer = new LeafSimScorer(simScorer, context.Reader(), this.pclass.term.Field(), true);
                    Explanation freqExplanation = Explanation.Match(freq, "freq, occurrences of term within document");
                    Explanation scoreExplanation = docScorer.Explain(doc, freqExplanation);
                    return Explanation.Match(scoreExplanation.GetValue(), "weight(" + GetQuery() + " in " + doc + ") [" + similarity.GetType().GetSimpleName() + "], result of:", scoreExplanation);
                }
            }

            return Explanation.NoMatch("no matching term");
        }

        public override int Count(LeafReaderContext context)
        {
            if (context.Reader().HasDeletions() == false)
            {
                Org.Apache.Lucene.Index.TermsEnum termsEnum = GetTermsEnum(context);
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
            Debug.Fail("states!=null");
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

        return new TermWeight(searcher, scoreMode, boost, termState);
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
    public override bool Equals(object other)
    {
        return SameClassAs(other) && term.Equals(((TermQuery)(other)).term);
    }

    public override int GetHashCode()
    {
        return ClassHash() ^ term.GetHashCode();
    }
}