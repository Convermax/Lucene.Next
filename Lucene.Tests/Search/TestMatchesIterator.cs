using Lucene.Document;
using Lucene.Index;
using Lucene.Tests.Search;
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
public class TestMatchesIterator : MatchesTestBase
{
    protected override string[] GetDocuments()
    {
        return new string[]
        {
            "w1 w2 w3 w4 w5",
            "w1 w3 w2 w3 zz",
            "w1 xx w2 yy w4",
            "w1 w2 w1 w4 w2 w3",
            "a phrase sentence with many phrase sentence iterations of a phrase sentence",
            "nothing matches this document"
        };
    }

    public virtual void TestTermQuery()
    {
        Term t = new Term(FIELD_WITH_OFFSETS, "w1");
        Query q = NamedMatches.WrapQuery("q", new TermQuery(t));
        CheckMatches(q, FIELD_WITH_OFFSETS, new int[][] { new[] { 0, 0, 0, 0, 2 }, new[] { 1, 0, 0, 0, 2 }, new[] { 2, 0, 0, 0, 2 }, new[] { 3, 0, 0, 0, 2, 2, 2, 6, 8 }, new[] { 4 } });
        CheckLabelCount(q, FIELD_WITH_OFFSETS, new int[] { 1, 1, 1, 1, 0, 0 });
        AssertIsLeafMatch(q, FIELD_WITH_OFFSETS);
        CheckSubMatches(q, new string[][] { new[] { "q" }, new[] { "q" }, new[] { "q" }, new[] { "q" }, new string[] { }, new string[] { } });
    }

    public virtual void TestTermQueryNoStoredOffsets()
    {
        Query q = new TermQuery(new Term(FIELD_NO_OFFSETS, "w1"));
        CheckMatches(q, FIELD_NO_OFFSETS, new int[][] { new[] { 0, 0, 0, -1, -1 }, new[] { 1, 0, 0, -1, -1 }, new[] { 2, 0, 0, -1, -1 }, new[] { 3, 0, 0, -1, -1, 2, 2, -1, -1 }, new[] { 4 } });
    }

    public virtual void TestTermQueryNoPositions()
    {
        foreach (string field in new string[]
        {
            FIELD_DOCS_ONLY,
            FIELD_FREQS
        }

        )
        {
            Query q = new TermQuery(new Term(field, "w1"));
            CheckNoPositionsMatches(q, field, new bool[] { true, true, true, true, false });
        }
    }

    public virtual void TestDisjunction()
    {
        Query w1 = NamedMatches.WrapQuery("w1", new TermQuery(new Term(FIELD_WITH_OFFSETS, "w1")));
        Query w3 = NamedMatches.WrapQuery("w3", new TermQuery(new Term(FIELD_WITH_OFFSETS, "w3")));
        Query q = new BooleanQuery.Builder().Add(w1, BooleanClause.Occur.SHOULD).Add(w3, BooleanClause.Occur.SHOULD).Build();
        CheckMatches(q, FIELD_WITH_OFFSETS, new int[][] { new[] { 0, 0, 0, 0, 2, 2, 2, 6, 8 }, new[] { 1, 0, 0, 0, 2, 1, 1, 3, 5, 3, 3, 9, 11 }, new[] { 2, 0, 0, 0, 2 }, new[] { 3, 0, 0, 0, 2, 2, 2, 6, 8, 5, 5, 15, 17 }, new[] { 4 } });
        CheckLabelCount(q, FIELD_WITH_OFFSETS, new int[] { 2, 2, 1, 2, 0, 0 });
        AssertIsLeafMatch(q, FIELD_WITH_OFFSETS);
        CheckSubMatches(q, new string[][] { new[] { "w1", "w3" }, new[] { "w1", "w3" }, new[] { "w1" }, new[] { "w1", "w3" }, new string[] { }, new string[] { } });
    }

    public virtual void TestDisjunctionNoPositions()
    {
        foreach (string field in new string[]
        {
            FIELD_DOCS_ONLY,
            FIELD_FREQS
        }

        )
        {
            Query q = new BooleanQuery.Builder().Add(new TermQuery(new Term(field, "w1")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term(field, "w3")), BooleanClause.Occur.SHOULD).Build();
            CheckNoPositionsMatches(q, field, new bool[] { true, true, true, true, false });
        }
    }

    public virtual void TestReqOpt()
    {
        Query q = new BooleanQuery.Builder().Add(new TermQuery(new Term(FIELD_WITH_OFFSETS, "w1")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term(FIELD_WITH_OFFSETS, "w3")), BooleanClause.Occur.MUST).Build();
        CheckMatches(q, FIELD_WITH_OFFSETS, new int[][] { new[] { 0, 0, 0, 0, 2, 2, 2, 6, 8 }, new[] { 1, 0, 0, 0, 2, 1, 1, 3, 5, 3, 3, 9, 11 }, new[] { 2 }, new[] { 3, 0, 0, 0, 2, 2, 2, 6, 8, 5, 5, 15, 17 }, new[] { 4 } });
        CheckLabelCount(q, FIELD_WITH_OFFSETS, new int[] { 2, 2, 0, 2, 0, 0 });
    }

    public virtual void TestReqOptNoPositions()
    {
        foreach (string field in new string[]
        {
            FIELD_DOCS_ONLY,
            FIELD_FREQS
        }

        )
        {
            Query q = new BooleanQuery.Builder().Add(new TermQuery(new Term(field, "w1")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term(field, "w3")), BooleanClause.Occur.MUST).Build();
            CheckNoPositionsMatches(q, field, new bool[] { true, true, false, true, false });
        }
    }

    public virtual void TestMinShouldMatch()
    {
        Query w1 = NamedMatches.WrapQuery("w1", new TermQuery(new Term(FIELD_WITH_OFFSETS, "w1")));
        Query w3 = NamedMatches.WrapQuery("w3", new TermQuery(new Term(FIELD_WITH_OFFSETS, "w3")));
        Query w4 = new TermQuery(new Term(FIELD_WITH_OFFSETS, "w4"));
        Query xx = NamedMatches.WrapQuery("xx", new TermQuery(new Term(FIELD_WITH_OFFSETS, "xx")));
        Query q = new BooleanQuery.Builder().Add(w3, BooleanClause.Occur.SHOULD).Add(new BooleanQuery.Builder().Add(w1, BooleanClause.Occur.SHOULD).Add(w4, BooleanClause.Occur.SHOULD).Add(xx, BooleanClause.Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build(), BooleanClause.Occur.SHOULD).Build();
        CheckMatches(q, FIELD_WITH_OFFSETS, new int[][] { new[] { 0, 0, 0, 0, 2, 2, 2, 6, 8, 3, 3, 9, 11 }, new[] { 1, 1, 1, 3, 5, 3, 3, 9, 11 }, new[] { 2, 0, 0, 0, 2, 1, 1, 3, 5, 4, 4, 12, 14 }, new[] { 3, 0, 0, 0, 2, 2, 2, 6, 8, 3, 3, 9, 11, 5, 5, 15, 17 }, new[] { 4 } });
        CheckLabelCount(q, FIELD_WITH_OFFSETS, new int[] { 3, 1, 3, 3, 0, 0 });
        AssertIsLeafMatch(q, FIELD_WITH_OFFSETS);
        CheckSubMatches(q, new string[][] { new[] { "w1", "w3" }, new[] { "w3" }, new[] { "w1", "xx" }, new[] { "w1", "w3" }, new string[] { }, new string[] { } });
    }

    public virtual void TestMinShouldMatchNoPositions()
    {
        foreach (string field in new string[]
        {
            FIELD_FREQS,
            FIELD_DOCS_ONLY
        }

        )
        {
            Query q = new BooleanQuery.Builder().Add(new TermQuery(new Term(field, "w3")), BooleanClause.Occur.SHOULD).Add(new BooleanQuery.Builder().Add(new TermQuery(new Term(field, "w1")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term(field, "w4")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term(field, "xx")), BooleanClause.Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build(), BooleanClause.Occur.SHOULD).Build();
            CheckNoPositionsMatches(q, field, new bool[] { true, true, true, true, false });
        }
    }

    public virtual void TestExclusion()
    {
        Query q = new BooleanQuery.Builder().Add(new TermQuery(new Term(FIELD_WITH_OFFSETS, "w3")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term(FIELD_WITH_OFFSETS, "zz")), BooleanClause.Occur.MUST_NOT).Build();
        CheckMatches(q, FIELD_WITH_OFFSETS, new int[][] { new[] { 0, 2, 2, 6, 8 }, new[] { 1 }, new[] { 2 }, new[] { 3, 5, 5, 15, 17 }, new[] { 4 } });
    }

    public virtual void TestExclusionNoPositions()
    {
        foreach (string field in new string[]
        {
            FIELD_FREQS,
            FIELD_DOCS_ONLY
        }

        )
        {
            Query q = new BooleanQuery.Builder().Add(new TermQuery(new Term(field, "w3")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term(field, "zz")), BooleanClause.Occur.MUST_NOT).Build();
            CheckNoPositionsMatches(q, field, new bool[] { true, false, false, true, false });
        }
    }

    public virtual void TestConjunction()
    {
        Query q = new BooleanQuery.Builder().Add(new TermQuery(new Term(FIELD_WITH_OFFSETS, "w3")), BooleanClause.Occur.MUST).Add(new TermQuery(new Term(FIELD_WITH_OFFSETS, "w4")), BooleanClause.Occur.MUST).Build();
        CheckMatches(q, FIELD_WITH_OFFSETS, new int[][] { new[] { 0, 2, 2, 6, 8, 3, 3, 9, 11 }, new[] { 1 }, new[] { 2 }, new[] { 3, 3, 3, 9, 11, 5, 5, 15, 17 }, new[] { 4 } });
    }

    public virtual void TestConjunctionNoPositions()
    {
        foreach (string field in new string[]
        {
            FIELD_FREQS,
            FIELD_DOCS_ONLY
        }

        )
        {
            Query q = new BooleanQuery.Builder().Add(new TermQuery(new Term(field, "w3")), BooleanClause.Occur.MUST).Add(new TermQuery(new Term(field, "w4")), BooleanClause.Occur.MUST).Build();
            CheckNoPositionsMatches(q, field, new bool[] { true, false, false, true, false });
        }
    }

    public virtual void TestWildcards()
    {
        Query q = new PrefixQuery(new Term(FIELD_WITH_OFFSETS, "x"));
        CheckMatches(q, FIELD_WITH_OFFSETS, new int[][] { new[] { 0 }, new[] { 1 }, new[] { 2, 1, 1, 3, 5 }, new[] { 3 }, new[] { 4 } });
        Query rq = new RegexpQuery(new Term(FIELD_WITH_OFFSETS, "w[1-2]"));
        CheckMatches(rq, FIELD_WITH_OFFSETS, new int[][] { new[] { 0, 0, 0, 0, 2, 1, 1, 3, 5 }, new[] { 1, 0, 0, 0, 2, 2, 2, 6, 8 }, new[] { 2, 0, 0, 0, 2, 2, 2, 6, 8 }, new[] { 3, 0, 0, 0, 2, 1, 1, 3, 5, 2, 2, 6, 8, 4, 4, 12, 14 }, new[] { 4 } });
        CheckLabelCount(rq, FIELD_WITH_OFFSETS, new int[] { 1, 1, 1, 1, 0 });
        AssertIsLeafMatch(rq, FIELD_WITH_OFFSETS);
    }

    public virtual void TestNoMatchWildcards()
    {
        Query nomatch = new PrefixQuery(new Term(FIELD_WITH_OFFSETS, "wibble"));
        Matches matches = searcher.CreateWeight(searcher.Rewrite(nomatch), ScoreMode.COMPLETE_NO_SCORES, 1).Matches(searcher.leafContexts[0], 0);
        AssertNull(matches);
    }

    public virtual void TestWildcardsNoPositions()
    {
        foreach (string field in new string[]
        {
            FIELD_FREQS,
            FIELD_DOCS_ONLY
        }

        )
        {
            Query q = new PrefixQuery(new Term(field, "x"));
            CheckNoPositionsMatches(q, field, new bool[] { false, false, true, false, false });
        }
    }

    public virtual void TestSynonymQuery()
    {
        Query q = new SynonymQuery.Builder(FIELD_WITH_OFFSETS).AddTerm(new Term(FIELD_WITH_OFFSETS, "w1")).AddTerm(new Term(FIELD_WITH_OFFSETS, "w2")).Build();
        CheckMatches(q, FIELD_WITH_OFFSETS, new int[][] { new[] { 0, 0, 0, 0, 2, 1, 1, 3, 5 }, new[] { 1, 0, 0, 0, 2, 2, 2, 6, 8 }, new[] { 2, 0, 0, 0, 2, 2, 2, 6, 8 }, new[] { 3, 0, 0, 0, 2, 1, 1, 3, 5, 2, 2, 6, 8, 4, 4, 12, 14 }, new[] { 4 } });
        AssertIsLeafMatch(q, FIELD_WITH_OFFSETS);
    }

    public virtual void TestSynonymQueryNoPositions()
    {
        foreach (string field in new string[]
        {
            FIELD_FREQS,
            FIELD_DOCS_ONLY
        }

        )
        {
            Query q = new SynonymQuery.Builder(field).AddTerm(new Term(field, "w1")).AddTerm(new Term(field, "w2")).Build();
            CheckNoPositionsMatches(q, field, new bool[] { true, true, true, true, false });
        }
    }

    public virtual void TestMultipleFields()
    {
        Query q = new BooleanQuery.Builder().Add(new TermQuery(new Term("id", "1")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term(FIELD_WITH_OFFSETS, "w3")), BooleanClause.Occur.MUST).Build();
        Weight w = searcher.CreateWeight(searcher.Rewrite(q), ScoreMode.COMPLETE, 1);
        LeafReaderContext ctx = searcher.leafContexts[ReaderUtil.SubIndex(1, searcher.leafContexts)];
        Matches m = w.Matches(ctx, 1 - ctx.docBase);
        AssertNotNull(m);
        CheckFieldMatches(m.GetMatches("id"), new int[] { -1, 0, 0, -1, -1 });
        CheckFieldMatches(m.GetMatches(FIELD_WITH_OFFSETS), new int[] { -1, 1, 1, 3, 5, 3, 3, 9, 11 });
        AssertNull(m.GetMatches("bogus"));
        HashSet<string> fields = new HashSet<string>();
        foreach (string field in m)
        {
            fields.Add(field);
        }

        AssertEquals(2, fields.Count);
        AssertTrue(fields.Contains(FIELD_WITH_OFFSETS));
        AssertTrue(fields.Contains("id"));
        AssertEquals(2, AssertingMatches.UnWrap(m).GetSubMatches().Count);
    }

    public virtual void TestSloppyPhraseQueryWithRepeats()
    {
        PhraseQuery pq = new PhraseQuery(10, FIELD_WITH_OFFSETS, "phrase", "sentence", "sentence");
        CheckMatches(pq, FIELD_WITH_OFFSETS, new int[][] { new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3 }, new[] { 4, 1, 6, 2, 43, 2, 11, 9, 75, 5, 11, 28, 75, 6, 11, 35, 75 } });
        CheckLabelCount(pq, FIELD_WITH_OFFSETS, new int[] { 0, 0, 0, 0, 1 });
        AssertIsLeafMatch(pq, FIELD_WITH_OFFSETS);
    }

    public virtual void TestSloppyPhraseQuery()
    {
        PhraseQuery pq = new PhraseQuery(4, FIELD_WITH_OFFSETS, "a", "sentence");
        CheckMatches(pq, FIELD_WITH_OFFSETS, new int[][] { new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3 }, new[] { 4, 0, 2, 0, 17, 6, 9, 35, 59, 9, 11, 58, 75 } });
        AssertIsLeafMatch(pq, FIELD_WITH_OFFSETS);
    }

    public virtual void TestExactPhraseQuery()
    {
        PhraseQuery pq = new PhraseQuery(FIELD_WITH_OFFSETS, "phrase", "sentence");
        CheckMatches(pq, FIELD_WITH_OFFSETS, new int[][] { new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3 }, new[] { 4, 1, 2, 2, 17, 5, 6, 28, 43, 10, 11, 60, 75 } });
        Term a = new Term(FIELD_WITH_OFFSETS, "a");
        Term s = new Term(FIELD_WITH_OFFSETS, "sentence");
        PhraseQuery pq2 = new PhraseQuery.Builder().Add(a).Add(s, 2).Build();
        CheckMatches(pq2, FIELD_WITH_OFFSETS, new int[][] { new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3 }, new[] { 4, 0, 2, 0, 17, 9, 11, 58, 75 } });
        AssertIsLeafMatch(pq2, FIELD_WITH_OFFSETS);
    }

    public virtual void TestSloppyMultiPhraseQuery()
    {
        Term p = new Term(FIELD_WITH_OFFSETS, "phrase");
        Term s = new Term(FIELD_WITH_OFFSETS, "sentence");
        Term i = new Term(FIELD_WITH_OFFSETS, "iterations");
        MultiPhraseQuery mpq = new MultiPhraseQuery.Builder().Add(p).Add(new Term[] { s, i }).SetSlop(4).Build();
        CheckMatches(mpq, FIELD_WITH_OFFSETS, new int[][] { new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3 }, new[] { 4, 1, 2, 2, 17, 5, 6, 28, 43, 5, 7, 28, 54, 10, 11, 60, 75 } });
        AssertIsLeafMatch(mpq, FIELD_WITH_OFFSETS);
    }

    public virtual void TestExactMultiPhraseQuery()
    {
        MultiPhraseQuery mpq = new MultiPhraseQuery.Builder().Add(new Term(FIELD_WITH_OFFSETS, "sentence")).Add(new Term[] { new Term(FIELD_WITH_OFFSETS, "with"), new Term(FIELD_WITH_OFFSETS, "iterations") }).Build();
        CheckMatches(mpq, FIELD_WITH_OFFSETS, new int[][] { new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3 }, new[] { 4, 2, 3, 9, 22, 6, 7, 35, 54 } });
        MultiPhraseQuery mpq2 = new MultiPhraseQuery.Builder().Add(new Term[] { new Term(FIELD_WITH_OFFSETS, "a"), new Term(FIELD_WITH_OFFSETS, "many") }).Add(new Term(FIELD_WITH_OFFSETS, "phrase")).Build();
        CheckMatches(mpq2, FIELD_WITH_OFFSETS, new int[][] { new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3 }, new[] { 4, 0, 1, 0, 8, 4, 5, 23, 34, 9, 10, 58, 66 } });
        AssertIsLeafMatch(mpq2, FIELD_WITH_OFFSETS);
    }

    public virtual void TestPointQuery()
    {
        IndexOrDocValuesQuery pointQuery = new IndexOrDocValuesQuery(IntPoint.NewExactQuery(FIELD_POINT, 10), NumericDocValuesField.NewSlowExactQuery(FIELD_POINT, 10));
        Term t = new Term(FIELD_WITH_OFFSETS, "w1");
        Query query = new BooleanQuery.Builder().Add(new TermQuery(t), BooleanClause.Occur.MUST).Add(pointQuery, BooleanClause.Occur.MUST).Build();
        CheckMatches(pointQuery, FIELD_WITH_OFFSETS, new int[][] { });
        CheckMatches(query, FIELD_WITH_OFFSETS, new int[][] { new[] { 0, 0, 0, 0, 2 }, new[] { 1, 0, 0, 0, 2 }, new[] { 2, 0, 0, 0, 2 }, new[] { 3, 0, 0, 0, 2, 2, 2, 6, 8 }, new[] { 4 } });
        pointQuery = new IndexOrDocValuesQuery(IntPoint.NewExactQuery(FIELD_POINT, 11), NumericDocValuesField.NewSlowExactQuery(FIELD_POINT, 11));
        query = new BooleanQuery.Builder().Add(new TermQuery(t), BooleanClause.Occur.MUST).Add(pointQuery, BooleanClause.Occur.MUST).Build();
        CheckMatches(query, FIELD_WITH_OFFSETS, new int[][] { });
        query = new BooleanQuery.Builder().Add(new TermQuery(t), BooleanClause.Occur.MUST).Add(pointQuery, BooleanClause.Occur.SHOULD).Build();
        CheckMatches(query, FIELD_WITH_OFFSETS, new int[][] { new[] { 0, 0, 0, 0, 2 }, new[] { 1, 0, 0, 0, 2 }, new[] { 2, 0, 0, 0, 2 }, new[] { 3, 0, 0, 0, 2, 2, 2, 6, 8 }, new[] { 4 } });
    }

    public virtual void TestMinimalSeekingWithWildcards()
    {
        SeekCountingLeafReader reader = new SeekCountingLeafReader(GetOnlyLeafReader(this.reader));
        this.searcher = new IndexSearcher(reader);
        Query query = new PrefixQuery(new Term(FIELD_WITH_OFFSETS, "w"));
        Weight w = searcher.CreateWeight(query.Rewrite(searcher), ScoreMode.COMPLETE, 1);
        // docs 0-3 match several different terms here, but we only seek to the first term and
        // then short-cut return; other terms are ignored until we try and iterate over matches
        int[] expectedSeeks = new int[]
        {
            1,
            1,
            1,
            1,
            6,
            6
        };
        int i = 0;
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            for (int doc = 0; doc < ctx.Reader().MaxDoc(); doc++)
            {
                reader.seeks = 0;
                w.Matches(ctx, doc);
                AssertEquals("Unexpected seek count on doc " + doc, expectedSeeks[i], reader.seeks);
                i++;
            }
        }
    }

    public virtual void TestFromSubIteratorsMethod()
    {
        int[][] checks = new[]
        {
            new[]
            {
                0
            },
            new[]
            {
                1
            },
            new[]
            {
                0,
                0
            },
            new[]
            {
                0,
                1
            },
            new[]
            {
                1,
                0
            },
            new[]
            {
                1,
                1
            },
            new[]
            {
                0,
                0,
                0
            },
            new[]
            {
                0,
                0,
                1
            },
            new[]
            {
                0,
                1,
                0
            },
            new[]
            {
                1,
                0,
                0
            },
            new[]
            {
                1,
                0,
                1
            },
            new[]
            {
                1,
                1,
                0
            },
            new[]
            {
                1,
                1,
                1
            }
        };
        foreach (int[] counts in checks)
        {
            IList<MatchesIterator> its = IntStream.Of(counts).MapToObj(v=>(MatchesIterator)new CountIterator(v)).Collect(Collectors.ToList<MatchesIterator>());
            int expectedCount = IntStream.Of(counts).Sum();
            MatchesIterator merged = DisjunctionMatchesIterator.FromSubIterators(its);
            int actualCount = 0;
            while (merged.Next())
            {
                actualCount++;
            }

            AssertEquals("Sub-iterator count is not right for: " + DummyArrays.ToString(counts), expectedCount, actualCount);
        }
    }

    internal class CountIterator : MatchesIterator
    {
        private int count;
        private int max;
        internal CountIterator(int count)
        {
            this.count = count;
            this.max = count;
        }

        public virtual bool Next()
        {
            if (count == 0)
            {
                return false;
            }
            else
            {
                count--;
                return true;
            }
        }

        public virtual int StartPosition()
        {
            return max - count;
        }

        public virtual int EndPosition()
        {
            return max - count;
        }

        public virtual int StartOffset()
        {
            throw new InvalidOperationException();
        }

        public virtual int EndOffset()
        {
            throw new InvalidOperationException();
        }

        public virtual MatchesIterator GetSubMatches()
        {
            throw new InvalidOperationException();
        }

        public virtual Query GetQuery()
        {
            throw new InvalidOperationException();
        }
    }

    private class SeekCountingLeafReader : FilterLeafReader
    {
        internal int seeks = 0;
        public SeekCountingLeafReader(LeafReader @in) : base(@in)
        {
        }

        public override Terms Terms(string field)
        {
            Terms terms = base.Terms(field);
            if (terms == null)
            {
                return null;
            }

            return new AnonymousLuceneIndexFilterLeafReaderFilterTerms(terms, this);
        }

        private sealed class AnonymousLuceneIndexFilterLeafReaderFilterTermsEnum : Lucene.Index.FilterLeafReader.FilterTermsEnum
        {
            public override bool SeekExact(BytesRef text)
            {
                this.pclass.seeks++;
                return base.SeekExact(text);
            }

            private readonly Lucene.Index.TermsEnum @in;
            private readonly SeekCountingLeafReader pclass;
            public AnonymousLuceneIndexFilterLeafReaderFilterTermsEnum(Lucene.Index.TermsEnum @in, SeekCountingLeafReader pclass) : base(@in)
            {
                this.pclass = pclass;
            }
        }

        private sealed class AnonymousLuceneIndexFilterLeafReaderFilterTerms : Lucene.Index.FilterLeafReader.FilterTerms
        {
            private readonly SeekCountingLeafReader pclass;
            public AnonymousLuceneIndexFilterLeafReaderFilterTerms(Terms @in, SeekCountingLeafReader pclass) : base(@in)
            {
                this.pclass = pclass;
            }

            public override Lucene.Index.TermsEnum GetEnumerator()
            {
                return new AnonymousLuceneIndexFilterLeafReaderFilterTermsEnum(base.GetEnumerator(), pclass);
            }
        }

        public override CacheHelper GetCoreCacheHelper()
        {
            return null;
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }
    }
}