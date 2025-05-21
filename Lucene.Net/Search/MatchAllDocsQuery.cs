using Org.Apache.Lucene.Index;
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
public sealed class MatchAllDocsQuery : Query
{
    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousConstantScoreWeight(this, boost);
    }

    private sealed class AnonymousBulkScorer : BulkScorer
    {
        public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
        {
            max = Math.Min(max, maxDoc);
            Score scorer = new Score();
            scorer.score = score;
            collector.SetScorer(scorer);
            for (int doc = min; doc < max; ++doc)
            {
                if (acceptDocs == null || acceptDocs[doc])
                {
                    collector.Collect(doc);
                }
            }

            return max == maxDoc ? DocIdSetIterator.NO_MORE_DOCS : max;
        }

        public override long Cost()
        {
            return maxDoc;
        }

        private readonly int maxDoc;
        private readonly float score;
        public AnonymousBulkScorer(int maxDoc, float score)
        {
            this.maxDoc = maxDoc;
            this.score = score;
        }
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {
        public override Scorer Get(long leadCost)
        {
            return new ConstantScoreScorer(Score(), scoreMode, DocIdSetIterator.All(context.Reader().MaxDoc()));
        }

        public override BulkScorer BulkScorer()
        {
            if (scoreMode.IsExhaustive() == false)
            {
                return base.BulkScorer();
            }

            float score = Score();
            int maxDoc = context.Reader().MaxDoc();
            return new AnonymousBulkScorer(maxDoc, score);
        }

        public override long Cost()
        {
            return context.Reader().MaxDoc();
        }

        private readonly LeafReaderContext context;
        public AnonymousScorerSupplier(LeafReaderContext context)
        {
            this.context = context;
        }
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        public override string ToString()
        {
            return "weight(" + this + ")";
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            return new AnonymousScorerSupplier(context);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        public override int Count(LeafReaderContext context)
        {
            return context.Reader().NumDocs();
        }
    }

    public override string ToString(string field)
    {
        return "*:*";
    }

    public override bool Equals(object o)
    {
        return SameClassAs(o);
    }

    public override int GetHashCode()
    {
        return ClassHash();
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }
}