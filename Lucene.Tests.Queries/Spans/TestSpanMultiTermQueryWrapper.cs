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

namespace Lucene.Queries.Spans;
public class TestSpanMultiTermQueryWrapper : LuceneTestCase
{
    private Lucene.Store.Directory directory;
    private IndexReader reader;
    private IndexSearcher searcher;
    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), directory);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field field = NewTextField("field", "", Field.Store.NO);
        doc.Add(field);
        field.SetStringValue("quick brown fox");
        iw.AddDocument(doc);
        field.SetStringValue("jumps over lazy broun dog");
        iw.AddDocument(doc);
        field.SetStringValue("jumps over extremely very lazy broxn dog");
        iw.AddDocument(doc);
        reader = iw.GetReader();
        iw.Dispose();
        searcher = NewSearcher(reader);
    }
    public override void Dispose()
    {
        reader.Dispose();
        directory.Dispose();
        base.Dispose();
    }

    public virtual void TestWildcard()
    {
        WildcardQuery wq = new WildcardQuery(new Term("field", "bro?n"));
        SpanQuery swq = new SpanMultiTermQueryWrapper<WildcardQuery>(wq);
        // will only match quick brown fox
        SpanFirstQuery sfq = new SpanFirstQuery(swq, 2);
        AssertEquals(1, searcher.Count(sfq));
    }

    public virtual void TestPrefix()
    {
        WildcardQuery wq = new WildcardQuery(new Term("field", "extrem*"));
        SpanQuery swq = new SpanMultiTermQueryWrapper<WildcardQuery>(wq);
        // will only match "jumps over extremely very lazy broxn dog"
        SpanFirstQuery sfq = new SpanFirstQuery(swq, 3);
        AssertEquals(1, searcher.Count(sfq));
    }

    public virtual void TestFuzzy()
    {
        FuzzyQuery fq = new FuzzyQuery(new Term("field", "broan"));
        SpanQuery sfq = new SpanMultiTermQueryWrapper<FuzzyQuery>(fq);
        // will not match quick brown fox
        SpanPositionRangeQuery sprq = new SpanPositionRangeQuery(sfq, 3, 6);
        AssertEquals(2, searcher.Count(sprq));
    }

    public virtual void TestFuzzy2()
    {
        // maximum of 1 term expansion
        FuzzyQuery fq = new FuzzyQuery(new Term("field", "broan"), 1, 0, 1, false);
        SpanQuery sfq = new SpanMultiTermQueryWrapper<FuzzyQuery>(fq);
        // will only match jumps over lazy broun dog
        SpanPositionRangeQuery sprq = new SpanPositionRangeQuery(sfq, 0, 100);
        AssertEquals(1, searcher.Count(sprq));
    }

    public virtual void TestNoSuchMultiTermsInNear()
    {
        // test to make sure non existent multiterms aren't throwing null pointer exceptions
        FuzzyQuery fuzzyNoSuch = new FuzzyQuery(new Term("field", "noSuch"), 1, 0, 1, false);
        SpanQuery spanNoSuch = new SpanMultiTermQueryWrapper<FuzzyQuery>(fuzzyNoSuch);
        SpanQuery term = new SpanTermQuery(new Term("field", "brown"));
        SpanQuery near = new SpanNearQuery(new SpanQuery[] { term, spanNoSuch }, 1, true);
        AssertEquals(0, searcher.Count(near));
        // flip order
        near = new SpanNearQuery(new SpanQuery[] { spanNoSuch, term }, 1, true);
        AssertEquals(0, searcher.Count(near));
        WildcardQuery wcNoSuch = new WildcardQuery(new Term("field", "noSuch*"));
        SpanQuery spanWCNoSuch = new SpanMultiTermQueryWrapper<WildcardQuery>(wcNoSuch);
        near = new SpanNearQuery(new SpanQuery[] { term, spanWCNoSuch }, 1, true);
        AssertEquals(0, searcher.Count(near));
        RegexpQuery rgxNoSuch = new RegexpQuery(new Term("field", "noSuch"));
        SpanQuery spanRgxNoSuch = new SpanMultiTermQueryWrapper<RegexpQuery>(rgxNoSuch);
        near = new SpanNearQuery(new SpanQuery[] { term, spanRgxNoSuch }, 1, true);
        AssertEquals(0, searcher.Count(near));
        PrefixQuery prfxNoSuch = new PrefixQuery(new Term("field", "noSuch"));
        SpanQuery spanPrfxNoSuch = new SpanMultiTermQueryWrapper<PrefixQuery>(prfxNoSuch);
        near = new SpanNearQuery(new SpanQuery[] { term, spanPrfxNoSuch }, 1, true);
        AssertEquals(0, searcher.Count(near));
        // test single noSuch
        near = new SpanNearQuery(new SpanQuery[] { spanPrfxNoSuch }, 1, true);
        AssertEquals(0, searcher.Count(near));
        // test double noSuch
        near = new SpanNearQuery(new SpanQuery[] { spanPrfxNoSuch, spanPrfxNoSuch }, 1, true);
        AssertEquals(0, searcher.Count(near));
    }

    public virtual void TestNoSuchMultiTermsInNotNear()
    {
        // test to make sure non existent multiterms aren't throwing non-matching field exceptions
        FuzzyQuery fuzzyNoSuch = new FuzzyQuery(new Term("field", "noSuch"), 1, 0, 1, false);
        SpanQuery spanNoSuch = new SpanMultiTermQueryWrapper<FuzzyQuery>(fuzzyNoSuch);
        SpanQuery term = new SpanTermQuery(new Term("field", "brown"));
        SpanNotQuery notNear = new SpanNotQuery(term, spanNoSuch, 0, 0);
        AssertEquals(1, searcher.Count(notNear));
        // flip
        notNear = new SpanNotQuery(spanNoSuch, term, 0, 0);
        AssertEquals(0, searcher.Count(notNear));
        // both noSuch
        notNear = new SpanNotQuery(spanNoSuch, spanNoSuch, 0, 0);
        AssertEquals(0, searcher.Count(notNear));
        WildcardQuery wcNoSuch = new WildcardQuery(new Term("field", "noSuch*"));
        SpanQuery spanWCNoSuch = new SpanMultiTermQueryWrapper<WildcardQuery>(wcNoSuch);
        notNear = new SpanNotQuery(term, spanWCNoSuch, 0, 0);
        AssertEquals(1, searcher.Count(notNear));
        RegexpQuery rgxNoSuch = new RegexpQuery(new Term("field", "noSuch"));
        SpanQuery spanRgxNoSuch = new SpanMultiTermQueryWrapper<RegexpQuery>(rgxNoSuch);
        notNear = new SpanNotQuery(term, spanRgxNoSuch, 1, 1);
        AssertEquals(1, searcher.Count(notNear));
        PrefixQuery prfxNoSuch = new PrefixQuery(new Term("field", "noSuch"));
        SpanQuery spanPrfxNoSuch = new SpanMultiTermQueryWrapper<PrefixQuery>(prfxNoSuch);
        notNear = new SpanNotQuery(term, spanPrfxNoSuch, 1, 1);
        AssertEquals(1, searcher.Count(notNear));
    }

    public virtual void TestNoSuchMultiTermsInOr()
    {
        // test to make sure non existent multiterms aren't throwing null pointer exceptions
        FuzzyQuery fuzzyNoSuch = new FuzzyQuery(new Term("field", "noSuch"), 1, 0, 1, false);
        SpanQuery spanNoSuch = new SpanMultiTermQueryWrapper<FuzzyQuery>(fuzzyNoSuch);
        SpanQuery term = new SpanTermQuery(new Term("field", "brown"));
        SpanOrQuery near = new SpanOrQuery(new SpanQuery[] { term, spanNoSuch });
        AssertEquals(1, searcher.Count(near));
        // flip
        near = new SpanOrQuery(new SpanQuery[] { spanNoSuch, term });
        AssertEquals(1, searcher.Count(near));
        WildcardQuery wcNoSuch = new WildcardQuery(new Term("field", "noSuch*"));
        SpanQuery spanWCNoSuch = new SpanMultiTermQueryWrapper<WildcardQuery>(wcNoSuch);
        near = new SpanOrQuery(new SpanQuery[] { term, spanWCNoSuch });
        AssertEquals(1, searcher.Count(near));
        RegexpQuery rgxNoSuch = new RegexpQuery(new Term("field", "noSuch"));
        SpanQuery spanRgxNoSuch = new SpanMultiTermQueryWrapper<RegexpQuery>(rgxNoSuch);
        near = new SpanOrQuery(new SpanQuery[] { term, spanRgxNoSuch });
        AssertEquals(1, searcher.Count(near));
        PrefixQuery prfxNoSuch = new PrefixQuery(new Term("field", "noSuch"));
        SpanQuery spanPrfxNoSuch = new SpanMultiTermQueryWrapper<PrefixQuery>(prfxNoSuch);
        near = new SpanOrQuery(new SpanQuery[] { term, spanPrfxNoSuch });
        AssertEquals(1, searcher.Count(near));
        near = new SpanOrQuery(new SpanQuery[] { spanPrfxNoSuch });
        AssertEquals(0, searcher.Count(near));
        near = new SpanOrQuery(new SpanQuery[] { spanPrfxNoSuch, spanPrfxNoSuch });
        AssertEquals(0, searcher.Count(near));
    }

    public virtual void TestNoSuchMultiTermsInSpanFirst()
    {
        // this hasn't been a problem
        FuzzyQuery fuzzyNoSuch = new FuzzyQuery(new Term("field", "noSuch"), 1, 0, 1, false);
        SpanQuery spanNoSuch = new SpanMultiTermQueryWrapper<FuzzyQuery>(fuzzyNoSuch);
        SpanQuery spanFirst = new SpanFirstQuery(spanNoSuch, 10);
        AssertEquals(0, searcher.Count(spanFirst));
        WildcardQuery wcNoSuch = new WildcardQuery(new Term("field", "noSuch*"));
        SpanQuery spanWCNoSuch = new SpanMultiTermQueryWrapper<WildcardQuery>(wcNoSuch);
        spanFirst = new SpanFirstQuery(spanWCNoSuch, 10);
        AssertEquals(0, searcher.Count(spanFirst));
        RegexpQuery rgxNoSuch = new RegexpQuery(new Term("field", "noSuch"));
        SpanQuery spanRgxNoSuch = new SpanMultiTermQueryWrapper<RegexpQuery>(rgxNoSuch);
        spanFirst = new SpanFirstQuery(spanRgxNoSuch, 10);
        AssertEquals(0, searcher.Count(spanFirst));
        PrefixQuery prfxNoSuch = new PrefixQuery(new Term("field", "noSuch"));
        SpanQuery spanPrfxNoSuch = new SpanMultiTermQueryWrapper<PrefixQuery>(prfxNoSuch);
        spanFirst = new SpanFirstQuery(spanPrfxNoSuch, 10);
        AssertEquals(0, searcher.Count(spanFirst));
    }

    public virtual void TestWrappedQueryIsNotModified()
    {
        PrefixQuery pq = new PrefixQuery(new Term("field", "test"));
        int pqHash = pq.GetHashCode();
        SpanMultiTermQueryWrapper<PrefixQuery> wrapper = new SpanMultiTermQueryWrapper<PrefixQuery>(pq);
        AssertEquals(pqHash, pq.GetHashCode());
        wrapper.SetRewriteMethod(new AnonymousSpanRewriteMethod());
        AssertEquals(pqHash, pq.GetHashCode());
    }

    private sealed class AnonymousSpanRewriteMethod : SpanMultiTermQueryWrapper<PrefixQuery>.SpanRewriteMethod
    {
        public override SpanQuery Rewrite(IndexSearcher indexSearcher, MultiTermQuery query)
        {
            return null;
        }
    }
}