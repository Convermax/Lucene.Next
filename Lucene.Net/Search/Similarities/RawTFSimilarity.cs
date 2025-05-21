using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Search.Similarities;
public class RawTFSimilarity : Similarity
{
    /// <summary>
    /// Default constructor: parameter-free
    /// </summary>
    public RawTFSimilarity() : base()
    {
    }

    /// <summary>
    /// Primary constructor.
    /// </summary>
    public RawTFSimilarity(bool discountOverlaps) : base(discountOverlaps)
    {
    }

    public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
    {
        return new AnonymousOrgApacheLuceneSearchSimilaritiesSimilaritySimScorer(boost);
    }

    private sealed class AnonymousOrgApacheLuceneSearchSimilaritiesSimilaritySimScorer : Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer
    {
        public override float Score(float freq, long norm)
        {
            return boost * freq;
        }

        private readonly float boost;
        public AnonymousOrgApacheLuceneSearchSimilaritiesSimilaritySimScorer(float boost)
        {
            this.boost = boost;
        }
    }
}