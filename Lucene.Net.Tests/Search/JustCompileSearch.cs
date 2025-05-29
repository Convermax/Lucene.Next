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
internal sealed class JustCompileSearch
{
    private static readonly string UNSUPPORTED_MSG = "unsupported: used for back-compat testing only !";
    internal sealed class JustCompileCollector : SimpleCollector
    {
        public override void Collect(int doc)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override void SetScorer(Scorable scorer)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override ScoreMode ScoreMode()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }
    }

    internal sealed class JustCompileDocIdSet : DocIdSet
    {
        public override DocIdSetIterator GetEnumerator()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override long RamBytesUsed()
        {
            return 0L;
        }
    }

    internal sealed class JustCompileDocIdSetIterator : DocIdSetIterator
    {
        public override int DocID()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override int NextDoc()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override long Cost()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }
    }

    internal sealed class JustCompileFieldComparator : FieldComparator<object>
    {
        public override void SetTopValue(object value)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override object Value(int slot)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override int Compare(int slot1, int slot2)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }
    }

    internal sealed class JustCompileFieldComparatorSource : FieldComparatorSource
    {
        public override FieldComparator<object> NewComparator(string fieldname, int numHits, Pruning pruning, bool reversed)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }
    }

    internal sealed class JustCompileFilteredDocIdSetIterator : FilteredDocIdSetIterator
    {
        public JustCompileFilteredDocIdSetIterator(DocIdSetIterator innerIter) : base(innerIter)
        {
        }

        protected override bool Match(int doc)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override long Cost()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }
    }

    internal sealed class JustCompileQuery : Query
    {
        public override string ToString(string field)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override void Visit(QueryVisitor visitor)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override bool Equals(object obj)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override int GetHashCode()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }
    }

    internal sealed class JustCompileScorer : Scorer
    {
        public override float Score()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override float GetMaxScore(int upTo)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override int DocID()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override DocIdSetIterator GetEnumerator()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }
    }

    internal sealed class JustCompileSimilarity : Similarity
    {
        public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override long ComputeNorm(FieldInvertState state)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }
    }

    internal sealed class JustCompileTopDocsCollector : TopDocsCollector<ScoreDoc>
    {
        protected JustCompileTopDocsCollector(PriorityQueue<ScoreDoc> pq) : base(pq)
        {
        }

        public override LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override TopDocs TopDocs()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override TopDocs TopDocs(int start)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override TopDocs TopDocs(int start, int end)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override ScoreMode ScoreMode()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }
    }

    internal sealed class JustCompileWeight : Weight
    {
        protected JustCompileWeight() : base(null)
        {
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            return new AnonymousScorerSupplier();
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                throw new NotSupportedException(UNSUPPORTED_MSG);
            }

            public override long Cost()
            {
                throw new NotSupportedException(UNSUPPORTED_MSG);
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }
    }
}