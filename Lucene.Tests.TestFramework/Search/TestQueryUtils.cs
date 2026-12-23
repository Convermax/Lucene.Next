using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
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
public class TestQueryUtils : LuceneTestCase
{
    private Lucene.Store.Directory dir;
    private IndexReader reader;
    private IndexSearcher searcher;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 5; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("f", "v", Field.Store.NO));
            iw.AddDocument(doc);
        }

        reader = iw.GetReader();
        iw.Dispose();
        searcher = NewSearcher(reader);
    }

    public override void TearDown()
    {
        reader.Dispose();
        dir.Dispose();
        base.TearDown();
    }

    public virtual void TestCheckSkipToDetectsBrokenAdvance()
    {
        Query q = new BrokenAdvanceQuery(new TermQuery(new Term("f", "v")));
        ExpectThrowsAnyOf<Exception>(DummyArrays.AsList(typeof(Xunit.Sdk.XunitException), typeof(InvalidOperationException)), (() => QueryUtils.CheckSkipTo(q, searcher)));
    }

    public virtual void TestCheckFirstSkipToDetectsBrokenAdvance()
    {
        Query q = new BrokenAdvanceQuery(new TermQuery(new Term("f", "v")));
        ExpectThrows(typeof(Xunit.Sdk.XunitException), (() => QueryUtils.CheckFirstSkipTo(q, searcher)));
    }

    public virtual void TestCheckSkipToDetectsWrongDocFromAdvance()
    {
        Query q = new SkipTooFarQuery(new TermQuery(new Term("f", "v")));
        ExpectThrows(typeof(Xunit.Sdk.XunitException), (() => QueryUtils.CheckSkipTo(q, searcher)));
    }

    public virtual void TestCheckFirstSkipToDetectsWrongDocFromAdvance()
    {
        Query q = new SkipTooFarQuery(new TermQuery(new Term("f", "v")));
        ExpectThrows(typeof(Xunit.Sdk.XunitException), (() => QueryUtils.CheckFirstSkipTo(q, searcher)));
    }

    public virtual void TestCheckSkipToDetectsUnstableScore()
    {
        Query q = new UnstableScoreQuery(new TermQuery(new Term("f", "v")));
        ExpectThrows(typeof(Xunit.Sdk.XunitException), (() => QueryUtils.CheckSkipTo(q, searcher)));
    }

    public virtual void TestCheckFirstSkipToDetectsUnstableScore()
    {
        Query q = new UnstableScoreQuery(new TermQuery(new Term("f", "v")));
        ExpectThrows(typeof(Xunit.Sdk.XunitException), (() => QueryUtils.CheckFirstSkipTo(q, searcher)));
    }

    public virtual void TestCheckSkipToDetectsScoreMismatch()
    {
        Query q = new ScoreMismatchQuery(new TermQuery(new Term("f", "v")));
        ExpectThrows(typeof(Xunit.Sdk.XunitException), (() => QueryUtils.CheckSkipTo(q, searcher)));
    }

    public virtual void TestCheckFirstSkipToDetectsScoreMismatch()
    {
        Query q = new ScoreMismatchQuery(new TermQuery(new Term("f", "v")));
        ExpectThrows(typeof(Xunit.Sdk.XunitException), (() => QueryUtils.CheckFirstSkipTo(q, searcher)));
    }

    public virtual void TestCheckSkipToDetectsEarlyTermination()
    {
        Lucene.Store.Directory localDir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), localDir);
        for (int i = 0; i < 5; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("f", "v", Field.Store.NO));
            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        IndexReader localReader = iw.GetReader();
        iw.Dispose();
        IndexSearcher localSearcher = NewSearcher(localReader, false);
        try
        {
            Query q = new EarlyTerminationQuery(new TermQuery(new Term("f", "v")));
            ExpectThrows(typeof(Xunit.Sdk.XunitException), (() => QueryUtils.CheckSkipTo(q, localSearcher)));
        }
        finally
        {
            localReader.Dispose();
            localDir.Dispose();
        }
    }

    public virtual void TestCheckFirstSkipToDetectsEarlyTermination()
    {
        Lucene.Store.Directory localDir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), localDir);
        for (int i = 0; i < 5; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("f", "v", Field.Store.NO));
            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        IndexReader localReader = iw.GetReader();
        iw.Dispose();
        IndexSearcher localSearcher = NewSearcher(localReader, false);
        try
        {
            Query q = new EarlyTerminationQuery(new TermQuery(new Term("f", "v")));
            ExpectThrows(typeof(Xunit.Sdk.XunitException), (() => QueryUtils.CheckFirstSkipTo(q, localSearcher)));
        }
        finally
        {
            localReader.Dispose();
            localDir.Dispose();
        }
    }

    // ---------------------------------------------------------------------------
    // Shared query/weight infrastructure
    // ---------------------------------------------------------------------------
    /// <summary>
    /// Base class for queries that wrap a delegate and substitute a broken scorer. Subclasses provide
    /// the scorer via {@link #wrapScorer}.
    /// </summary>
    private abstract class BrokenQuery : Query
    {
        internal readonly Query @delegate;
        internal BrokenQuery(Query @delegate)
        {
            this.@delegate = @delegate;
        }

        internal abstract Scorer WrapScorer(Scorer inner);
        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousFilterWeight(this, @delegate.CreateWeight(searcher, scoreMode, boost), this);
        }

        private sealed class AnonymousFilterWeight : FilterWeight
        {
            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                Scorer inner = @in.Scorer(context);
                if (inner == null)
                    return null;
                return new DefaultScorerSupplier(this.pclass.WrapScorer(inner));
            }

            private readonly Lucene.Search.Query query;
            private readonly Lucene.Search.Weight weight;
            private readonly BrokenQuery pclass;
            public AnonymousFilterWeight(Lucene.Search.Query query, Lucene.Search.Weight weight, BrokenQuery pclass) : base(query, weight)
            {
                this.pclass = pclass;
            }
        }

        public override string ToString(string field)
        {
            return GetType().GetSimpleName() + "(" + @delegate.ToString(field) + ")";
        }

        public override void Visit(QueryVisitor visitor)
        {
            @delegate.Visit(visitor);
        }

        public override bool Equals(Query obj)
        {
            return SameClassAs(obj) && @delegate.Equals(((BrokenQuery)(obj)).@delegate);
        }

        public override int GetHashCode()
        {
            return ClassHash() ^ @delegate.GetHashCode();
        }
    }

    // ---------------------------------------------------------------------------
    // Broken query variants
    // ---------------------------------------------------------------------------
    /// <summary>
    /// advance() always returns NO_MORE_DOCS regardless of whether matches exist.
    /// </summary>
    private sealed class BrokenAdvanceQuery : BrokenQuery
    {
        internal BrokenAdvanceQuery(Query @delegate) : base(@delegate)
        {
        }

        internal override Scorer WrapScorer(Scorer inner)
        {
            DocIdSetIterator innerIter = inner.GetEnumerator();
            int[] docId = new[]
            {
                -1
            };
            DocIdSetIterator iter = new AnonymousDocIdSetIterator(docId, innerIter);
            return ScorerForIter(inner, iter);
        }

        private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
        {
            public override int DocID()
            {
                return docId[0];
            }

            public override int NextDoc()
            {
                return docId[0] = innerIter.NextDoc();
            }

            public override int Advance(int target)
            {
                return docId[0] = NO_MORE_DOCS;
            }

            public override long Cost()
            {
                return innerIter.Cost();
            }

            private readonly int[] docId;
            private readonly DocIdSetIterator innerIter;
            public AnonymousDocIdSetIterator(int[] docId, DocIdSetIterator innerIter)
            {
                this.docId = docId;
                this.innerIter = innerIter;
            }
        }
    }

    /// <summary>
    /// advance() calls the real advance but then steps one doc further, so the scorer lands on the
    /// wrong document.
    /// </summary>
    private sealed class SkipTooFarQuery : BrokenQuery
    {
        internal SkipTooFarQuery(Query @delegate) : base(@delegate)
        {
        }

        internal override Scorer WrapScorer(Scorer inner)
        {
            DocIdSetIterator innerIter = inner.GetEnumerator();
            int[] docId = new[]
            {
                -1
            };
            DocIdSetIterator iter = new AnonymousDocIdSetIterator1(docId, innerIter);
            return ScorerForIter(inner, iter);
        }

        private sealed class AnonymousDocIdSetIterator1 : DocIdSetIterator
        {
            public override int DocID()
            {
                return docId[0];
            }

            public override int NextDoc()
            {
                return docId[0] = innerIter.NextDoc();
            }

            public override int Advance(int target)
            {
                int doc = innerIter.Advance(target);
                if (doc != NO_MORE_DOCS)
                {
                    // skip one too far
                    doc = innerIter.NextDoc();
                }

                return docId[0] = doc;
            }

            public override long Cost()
            {
                return innerIter.Cost();
            }

            private readonly int[] docId;
            private readonly DocIdSetIterator innerIter;
            public AnonymousDocIdSetIterator1(int[] docId, DocIdSetIterator innerIter)
            {
                this.docId = docId;
                this.innerIter = innerIter;
            }
        }
    }

    /// <summary>
    /// score() adds 1.0 on every even call per document, producing different values on successive
    /// calls to score() for the same document. The per-doc call counter ensures the outer scorer
    /// (called once per doc) and the shadow scorer's first call always agree, so the spurious
    /// scoreDiff check does not fire — only the scorerDiff (stability) check does.
    /// </summary>
    private sealed class UnstableScoreQuery : BrokenQuery
    {
        internal UnstableScoreQuery(Query @delegate) : base(@delegate)
        {
        }

        internal override Scorer WrapScorer(Scorer inner)
        {
            DocIdSetIterator innerIter = inner.GetEnumerator();
            int[] docId = new[]
            {
                -1
            };
            DocIdSetIterator iter = new AnonymousDocIdSetIterator2(docId, innerIter);
            return new AnonymousScorer(inner, iter);
        }

        private sealed class AnonymousDocIdSetIterator2 : DocIdSetIterator
        {
            public override int DocID()
            {
                return docId[0];
            }

            public override int NextDoc()
            {
                return docId[0] = innerIter.NextDoc();
            }

            public override int Advance(int target)
            {
                return docId[0] = innerIter.Advance(target);
            }

            public override long Cost()
            {
                return innerIter.Cost();
            }

            private readonly int[] docId;
            private readonly DocIdSetIterator innerIter;
            public AnonymousDocIdSetIterator2(int[] docId, DocIdSetIterator innerIter)
            {
                this.docId = docId;
                this.innerIter = innerIter;
            }
        }

        private sealed class AnonymousScorer : Scorer
        {
            private int lastScoredDoc = -2;
            private int scoreCallCount = 0;
            public override float Score()
            {
                int doc = DocID();
                if (doc != lastScoredDoc)
                {
                    lastScoredDoc = doc;
                    scoreCallCount = 0;
                }

                return inner.Score() + (++scoreCallCount % 2 == 0 ? 1F : 0F);
            }

            public override float GetMaxScore(int upTo)
            {
                return inner.GetMaxScore(upTo) + 1F;
            }

            public override int DocID()
            {
                return iter.DocID();
            }

            public override DocIdSetIterator GetEnumerator()
            {
                return iter;
            }

            private readonly Scorer inner;
            private readonly DocIdSetIterator iter;
            public AnonymousScorer(Scorer inner, DocIdSetIterator iter)
            {
                this.inner = inner;
                this.iter = iter;
            }
        }
    }

    /// <summary>
    /// score() returns a value inflated by 100 when the current doc was reached via advance(), and the
    /// real score when reached via nextDoc(). This makes the score differ between the two navigation
    /// paths.
    /// </summary>
    private sealed class ScoreMismatchQuery : BrokenQuery
    {
        internal ScoreMismatchQuery(Query @delegate) : base(@delegate)
        {
        }

        internal override Scorer WrapScorer(Scorer inner)
        {
            DocIdSetIterator innerIter = inner.GetEnumerator();
            int[] docId = new[]
            {
                -1
            };
            bool[] lastWasAdvance = new[]
            {
                false
            };
            DocIdSetIterator iter = new AnonymousDocIdSetIterator3(docId, lastWasAdvance, innerIter);
            return new AnonymousScorer1(lastWasAdvance, inner, iter);
        }

        private sealed class AnonymousDocIdSetIterator3 : DocIdSetIterator
        {
            public override int DocID()
            {
                return docId[0];
            }

            public override int NextDoc()
            {
                lastWasAdvance[0] = false;
                return docId[0] = innerIter.NextDoc();
            }

            public override int Advance(int target)
            {
                lastWasAdvance[0] = true;
                return docId[0] = innerIter.Advance(target);
            }

            public override long Cost()
            {
                return innerIter.Cost();
            }

            private readonly int[] docId;
            private readonly bool[] lastWasAdvance;
            private readonly DocIdSetIterator innerIter;
            public AnonymousDocIdSetIterator3(int[] docId, bool[] lastWasAdvance, DocIdSetIterator innerIter)
            {
                this.docId = docId;
                this.lastWasAdvance = lastWasAdvance;
                this.innerIter = innerIter;
            }
        }

        private sealed class AnonymousScorer1 : Scorer
        {
            public override float Score()
            {
                return lastWasAdvance[0] ? inner.Score() + 100F : inner.Score();
            }

            public override float GetMaxScore(int upTo)
            {
                return inner.GetMaxScore(upTo) + 100F;
            }

            public override int DocID()
            {
                return iter.DocID();
            }

            public override DocIdSetIterator GetEnumerator()
            {
                return iter;
            }

            private readonly bool[] lastWasAdvance;
            private readonly Scorer inner;
            private readonly DocIdSetIterator iter;
            public AnonymousScorer1(bool[] lastWasAdvance, Scorer inner, DocIdSetIterator iter)
            {
                this.lastWasAdvance = lastWasAdvance;
                this.inner = inner;
                this.iter = iter;
            }
        }
    }

    /// <summary>
    /// nextDoc() returns NO_MORE_DOCS after the very first call, even when further matches remain.
    /// advance() is unaffected so a freshly created scorer (as used by assertNoPastSegmentEnd) can
    /// still find documents past the prematurely stopped position.
    /// </summary>
    private sealed class EarlyTerminationQuery : BrokenQuery
    {
        internal EarlyTerminationQuery(Query @delegate) : base(@delegate)
        {
        }

        internal override Scorer WrapScorer(Scorer inner)
        {
            DocIdSetIterator innerIter = inner.GetEnumerator();
            int[] docId = new[]
            {
                -1
            };
            bool[] exhausted = new[]
            {
                false
            };
            DocIdSetIterator iter = new AnonymousDocIdSetIterator4(docId, exhausted, innerIter);
            return ScorerForIter(inner, iter);
        }

        private sealed class AnonymousDocIdSetIterator4 : DocIdSetIterator
        {
            public override int DocID()
            {
                return docId[0];
            }

            public override int NextDoc()
            {
                if (exhausted[0])
                    return docId[0] = NO_MORE_DOCS;
                exhausted[0] = true;
                return docId[0] = innerIter.NextDoc();
            }

            public override int Advance(int target)
            {
                exhausted[0] = true;
                return docId[0] = innerIter.Advance(target);
            }

            public override long Cost()
            {
                return innerIter.Cost();
            }

            private readonly int[] docId;
            private readonly bool[] exhausted;
            private readonly DocIdSetIterator innerIter;
            public AnonymousDocIdSetIterator4(int[] docId, bool[] exhausted, DocIdSetIterator innerIter)
            {
                this.docId = docId;
                this.exhausted = exhausted;
                this.innerIter = innerIter;
            }
        }
    }

    // ---------------------------------------------------------------------------
    // Helper
    // ---------------------------------------------------------------------------
    /// <summary>
    /// Wraps a scorer's scoring logic with a replacement iterator.
    /// </summary>
    private static Scorer ScorerForIter(Scorer inner, DocIdSetIterator iter)
    {
        return new AnonymousScorer2(inner, iter);
    }

    private sealed class AnonymousScorer2 : Scorer
    {
        public override float Score()
        {
            return inner.Score();
        }

        public override float GetMaxScore(int upTo)
        {
            return inner.GetMaxScore(upTo);
        }

        public override int DocID()
        {
            return iter.DocID();
        }

        public override DocIdSetIterator GetEnumerator()
        {
            return iter;
        }

        private readonly Scorer inner;
        private readonly DocIdSetIterator iter;
        public AnonymousScorer2(Scorer inner, DocIdSetIterator iter)
        {
            this.inner = inner;
            this.iter = iter;
        }
    }
}