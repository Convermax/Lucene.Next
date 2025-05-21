using Org.Apache.Lucene.Index;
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
internal abstract class VectorSimilarityValuesSource : DoubleValuesSource
{
    protected readonly string fieldName;
    public VectorSimilarityValuesSource(string fieldName)
    {
        this.fieldName = fieldName;
    }

    public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
    {
        VectorScorer scorer = GetScorer(ctx);
        if (scorer == null)
        {
            return DoubleValues.EMPTY;
        }

        DocIdSetIterator iterator = scorer.GetEnumerator();
        return new AnonymousDoubleValues(scorer, iterator);
    }

    private sealed class AnonymousDoubleValues : DoubleValues
    {
        public override double DoubleValue()
        {
            return scorer.Score();
        }

        public override bool AdvanceExact(int doc)
        {
            return doc >= iterator.DocID() && (iterator.DocID() == doc || iterator.Advance(doc) == doc);
        }

        private readonly VectorScorer scorer;
        private readonly DocIdSetIterator iterator;
        public AnonymousDoubleValues(VectorScorer scorer, DocIdSetIterator iterator)
        {
            this.scorer = scorer;
            this.iterator = iterator;
        }
    }

    protected abstract VectorScorer GetScorer(LeafReaderContext ctx);
    public override bool NeedsScores()
    {
        return false;
    }

    public override DoubleValuesSource Rewrite(IndexSearcher reader)
    {
        return this;
    }

    public override bool IsCacheable(LeafReaderContext ctx)
    {
        return true;
    }
}