using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Tests.Search;
public sealed class BlockScoreQueryWrapper : Query
{
    private readonly Query query;
    private readonly int blockLength;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public BlockScoreQueryWrapper(Query query, int blockLength)
    {
        this.query = Objects.RequireNonNull(query);
        this.blockLength = blockLength;
    }

    public override string ToString(string field)
    {
        return query.ToString(field);
    }

    public override bool Equals(Query obj)
    {
        if (obj == null || GetType() != obj.GetType())
        {
            return false;
        }

        BlockScoreQueryWrapper that = (BlockScoreQueryWrapper)(obj);
        return Objects.Equals(query, that.query) && blockLength == that.blockLength;
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + query.GetHashCode();
        h = 31 * h + blockLength;
        return h;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Query rewritten = query.Rewrite(indexSearcher);
        if (rewritten != query)
        {
            return new BlockScoreQueryWrapper(rewritten, blockLength);
        }

        return base.Rewrite(indexSearcher);
    }

    public override void Visit(QueryVisitor visitor)
    {
        query.Visit(visitor);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        Weight inWeight = query.CreateWeight(searcher, scoreMode, boost);
        if (scoreMode.NeedsScores() == false)
        {
            return inWeight;
        }

        return new AnonymousWeight(this, inWeight);
    }

    private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
    {
        private int[] docs;
        private readonly AnonymousScorer aclass;

        public AnonymousDocIdSetIterator(int[] docs, AnonymousScorer aclass)
        {
            this.docs = docs;
            this.aclass = aclass;
        }

        public override int NextDoc()
        {
            if (Asserts.Enabled && !(docs[this.aclass.i] != NO_MORE_DOCS))
                throw new InvalidOperationException("docs[i]!=NO_MORE_DOCS");
            return docs[++this.aclass.i];
        }

        public override int DocID()
        {
            return docs[this.aclass.i];
        }

        public override long Cost()
        {
            return docs.Length - 2;
        }

        public override int Advance(int target)
        {
            this.aclass.i = DummyArrays.BinarySearch(docs, target);
            if (this.aclass.i < 0)
            {
                this.aclass.i = -1 - this.aclass.i;
            }

            if (Asserts.Enabled && !(docs[this.aclass.i] >= target))
                throw new InvalidOperationException("docs[i]>=target");
            return docs[this.aclass.i];
        }
    }

    private sealed class AnonymousScorer : Scorer
    {
        internal int i = 0;
        public override int DocID()
        {
            return docs[i];
        }

        public override float Score()
        {
            return scores[i];
        }

        public override DocIdSetIterator GetEnumerator()
        {
            return new AnonymousDocIdSetIterator(docs, this);
        }

        private int StartOfBlock(int target)
        {
            int i = DummyArrays.BinarySearch(docs, target);
            if (i < 0)
            {
                i = -1 - i;
            }

            return i - i % this.pclass.blockLength;
        }

        private int EndOfBlock(int target)
        {
            return Math.Min(StartOfBlock(target) + this.pclass.blockLength, docs.Length - 1);
        }

        internal int lastShallowTarget = -1;
        public override int AdvanceShallow(int target)
        {
            lastShallowTarget = target;
            if (target == DocIdSetIterator.NO_MORE_DOCS)
            {
                return DocIdSetIterator.NO_MORE_DOCS;
            }

            return docs[EndOfBlock(target)] - 1;
        }

        public override float GetMaxScore(int upTo)
        {
            float max = 0;
            for (int j = StartOfBlock(Math.Max(docs[i], lastShallowTarget));; ++j)
            {
                if (docs[j] > upTo)
                {
                    break;
                }

                max = Math.Max(max, scores[j]);
                if (j == docs.Length - 1)
                {
                    break;
                }
            }

            return max;
        }

        private readonly BlockScoreQueryWrapper pclass;
        private readonly int[] docs;
        private readonly float[] scores;
        public AnonymousScorer(BlockScoreQueryWrapper pclass, int[] docs, float[] scores)
        {
            this.pclass = pclass;
            this.docs = docs;
            this.scores = scores;
        }
    }

    private sealed class AnonymousWeight : Weight
    {
        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return inWeight.IsCacheable(ctx);
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            Scorer inScorer = inWeight.Scorer(context);
            if (inScorer == null)
            {
                return null;
            }

            int[] tmpDocs = new int[2];
            float[] tmpScores = new float[2];
            tmpDocs[0] = -1;
            DocIdSetIterator it = inScorer.GetEnumerator();
            int i = 1;
            for (int doc = it.NextDoc();; doc = it.NextDoc())
            {
                tmpDocs = ArrayUtil.Grow(tmpDocs, i + 1);
                tmpScores = ArrayUtil.Grow(tmpScores, i + 1);
                tmpDocs[i] = doc;
                if (doc == DocIdSetIterator.NO_MORE_DOCS)
                {
                    i++;
                    break;
                }

                tmpScores[i] = inScorer.Score();
                i++;
            }

            int[] docs = ArrayUtil.CopyOfSubArray(tmpDocs, 0, i);
            float[] scores = ArrayUtil.CopyOfSubArray(tmpScores, 0, i);
            var scorer = new AnonymousScorer(pclass, docs, scores);
            return new DefaultScorerSupplier(scorer);
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            return inWeight.Explain(context, doc);
        }

        private readonly Weight inWeight;
        private readonly BlockScoreQueryWrapper pclass;
        public AnonymousWeight(BlockScoreQueryWrapper pclass,  Weight inWeight) : base(pclass)
        {
            this.inWeight = inWeight;
            this.pclass = pclass;
        }
    }
}