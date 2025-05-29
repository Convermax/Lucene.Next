using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
using Org.Apache.Lucene.Tests.Util;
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
public class TestBlendedTermQuery : LuceneTestCase
{
    public virtual void TestEquals()
    {
        Term t1 = new Term("foo", "bar");
        BlendedTermQuery bt1 = new BlendedTermQuery.Builder().Add(t1).Build();
        BlendedTermQuery bt2 = new BlendedTermQuery.Builder().Add(t1).Build();
        QueryUtils.CheckEqual(bt1, bt2);
        bt1 = new BlendedTermQuery.Builder().SetRewriteMethod(BlendedTermQuery.BOOLEAN_REWRITE).Add(t1).Build();
        bt2 = new BlendedTermQuery.Builder().SetRewriteMethod(BlendedTermQuery.DISJUNCTION_MAX_REWRITE).Add(t1).Build();
        QueryUtils.CheckUnequal(bt1, bt2);
        Term t2 = new Term("foo", "baz");
        bt1 = new BlendedTermQuery.Builder().Add(t1).Add(t2).Build();
        bt2 = new BlendedTermQuery.Builder().Add(t2).Add(t1).Build();
        QueryUtils.CheckEqual(bt1, bt2);
        float boost1 = Random().NextFloat();
        float boost2 = Random().NextFloat();
        bt1 = new BlendedTermQuery.Builder().Add(t1, boost1).Add(t2, boost2).Build();
        bt2 = new BlendedTermQuery.Builder().Add(t2, boost2).Add(t1, boost1).Build();
        QueryUtils.CheckEqual(bt1, bt2);
    }

    public virtual void TestToString()
    {
        AssertEquals("Blended()", new BlendedTermQuery.Builder().Build().ToString());
        Term t1 = new Term("foo", "bar");
        AssertEquals("Blended(foo:bar)", new BlendedTermQuery.Builder().Add(t1).Build().ToString());
        Term t2 = new Term("foo", "baz");
        AssertEquals("Blended(foo:bar foo:baz)", new BlendedTermQuery.Builder().Add(t1).Add(t2).Build().ToString());
        AssertEquals("Blended((foo:bar)^4.0 (foo:baz)^3.0)", new BlendedTermQuery.Builder().Add(t1, 4).Add(t2, 3).Build().ToString());
    }

    public virtual void TestBlendedScores()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("f", "a", Store.NO));
        w.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("f", "b", Store.NO));
        for (int i = 0; i < 10; ++i)
        {
            w.AddDocument(doc);
        }

        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        BlendedTermQuery query = new BlendedTermQuery.Builder().SetRewriteMethod(new BlendedTermQuery.DisjunctionMaxRewrite(0F)).Add(new Term("f", "a")).Add(new Term("f", "b")).Build();
        TopDocs topDocs = searcher.Search(query, 20);
        AssertEquals(11, topDocs.totalHits.Value());
        // All docs must have the same score
        for (int i = 0; i < topDocs.scoreDocs.Length; ++i)
        {
            AssertEquals(topDocs.scoreDocs[0].score, topDocs.scoreDocs[i].score, 0.0F);
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }
}