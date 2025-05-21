using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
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
public class TestNot : LuceneTestCase
{
    public virtual void TestNot()
    {
        Org.Apache.Lucene.Store.Directory store = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), store);
        Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
        d1.Add(NewTextField("field", "a b", Field.Store.YES));
        writer.AddDocument(d1);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term("field", "a")), BooleanClause.Occur.SHOULD);
        query.Add(new TermQuery(new Term("field", "b")), BooleanClause.Occur.MUST_NOT);
        ScoreDoc[] hits = searcher.Search(query.Build(), 1000).scoreDocs;
        AssertEquals(0, hits.Length);
        writer.Dispose();
        reader.Dispose();
        store.Dispose();
    }
}