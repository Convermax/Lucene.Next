using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Util;

namespace Lucene.Search;

internal sealed class JustCompileSearch
{
    private static readonly string UnsupportedMsg = "unsupported: used for back-compat testing only !";
    internal sealed class JustCompileCollector : SimpleCollector
    {
        public override void Collect(int doc)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override void SetScorer(Scorable scorer)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override ScoreMode ScoreMode
        {
            get
            {
                throw new NotSupportedException(UnsupportedMsg);
            }
        }
    }

    internal sealed class JustCompileDocIdSet : DocIdSet
    {
        public override DocIdSetIterator GetIterator()
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override long RamBytesUsed => 0L;
    }

    internal sealed class JustCompileDocIdSetIterator : DocIdSetIterator
    {
        public override int DocID
        {
            get
            {
                throw new NotSupportedException(UnsupportedMsg);
            }
        }

        public override int NextDoc()
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override long Cost
        {
            get
            {
                throw new NotSupportedException(UnsupportedMsg);
            }
        }
    }

    //internal sealed class JustCompileFieldComparator : FieldComparator
    //{
    //    public override void SetTopValue(object value)
    //    {
    //        throw new NotSupportedException(UnsupportedMsg);
    //    }

    //    public override object ObjValue(int slot)
    //    {
    //        throw new NotSupportedException(UnsupportedMsg);
    //    }

    //    public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
    //    {
    //        throw new NotSupportedException(UnsupportedMsg);
    //    }

    //    public override int Compare(int slot1, int slot2)
    //    {
    //        throw new NotSupportedException(UnsupportedMsg);
    //    }
    //}

    internal sealed class JustCompileFieldComparatorSource : IFieldComparatorSource
    {
        public FieldComparator NewComparator(string fieldname, int numHits, Pruning pruning, bool reversed)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }
    }

    internal sealed class JustCompileFilteredDocIdSetIterator : FilteredDocIdSetIterator
    {
        public JustCompileFilteredDocIdSetIterator(DocIdSetIterator innerIter) : base(innerIter)
        {
        }

        protected override bool Match(int doc)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override long Cost
        {
            get
            {
                throw new NotSupportedException(UnsupportedMsg);
            }
        }
    }

    internal sealed class JustCompileQuery : Query
    {
        public override string ToString(string field)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override void Visit(QueryVisitor visitor)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override bool Equals(Query obj)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override int GetHashCode()
        {
            throw new NotSupportedException(UnsupportedMsg);
        }
    }

    internal sealed class JustCompileScorer : Scorer
    {
        public override float Score()
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override float GetMaxScore(int upTo)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override int DocID
        {
            get
            {
                throw new NotSupportedException(UnsupportedMsg);
            }
        }

        public override DocIdSetIterator GetIterator()
        {
            throw new NotSupportedException(UnsupportedMsg);
        }
    }

    internal sealed class JustCompileSimilarity : Similarity
    {
        public override Similarity.SimScorer GetScorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override long ComputeNorm(FieldInvertState state)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }
    }

    internal sealed class JustCompileTopDocsCollector : TopDocsCollector<ScoreDoc>
    {
        internal JustCompileTopDocsCollector(PriorityQueue<ScoreDoc> pq) : base(pq)
        {
        }

        public override ILeafCollector GetLeafCollector(LeafReaderContext context)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override TopDocs GetTopDocs()
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override TopDocs GetTopDocs(int start)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override TopDocs GetTopDocs(int start, int end)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override ScoreMode ScoreMode
        {
            get
            {
                throw new NotSupportedException(UnsupportedMsg);
            }
        }
    }

    internal sealed class JustCompileWeight : Weight
    {
        internal JustCompileWeight() : base(null)
        {
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
        {
            return new AnonymousScorerSupplier();
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                throw new NotSupportedException(UnsupportedMsg);
            }

            public override long Cost
            {
                get
                {
                    throw new NotSupportedException(UnsupportedMsg);
                }
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }
    }
}
