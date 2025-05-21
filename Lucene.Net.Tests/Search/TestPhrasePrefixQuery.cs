using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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
public class TestPhrasePrefixQuery : LuceneTestCase
{
    /// <summary>
    /// </summary>
    public virtual void TestPhrasePrefix()
    {
        Org.Apache.Lucene.Store.Directory indexStore = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexStore);
        Org.Apache.Lucene.Document.Document doc1 = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Document doc3 = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Document doc4 = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Document doc5 = new Org.Apache.Lucene.Document.Document();
        doc1.Add(NewTextField("body", "blueberry pie", Field.Store.YES));
        doc2.Add(NewTextField("body", "blueberry strudel", Field.Store.YES));
        doc3.Add(NewTextField("body", "blueberry pizza", Field.Store.YES));
        doc4.Add(NewTextField("body", "blueberry chewing gum", Field.Store.YES));
        doc5.Add(NewTextField("body", "piccadilly circus", Field.Store.YES));
        writer.AddDocument(doc1);
        writer.AddDocument(doc2);
        writer.AddDocument(doc3);
        writer.AddDocument(doc4);
        writer.AddDocument(doc5);
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        // PhrasePrefixQuery query1 = new PhrasePrefixQuery();
        MultiPhraseQuery.Builder query1builder = new MultiPhraseQuery.Builder();
        // PhrasePrefixQuery query2 = new PhrasePrefixQuery();
        MultiPhraseQuery.Builder query2builder = new MultiPhraseQuery.Builder();
        query1builder.Add(new Term("body", "blueberry"));
        query2builder.Add(new Term("body", "strawberry"));
        LinkedList<Term> termsWithPrefix = new LinkedList();
        // this TermEnum gives "piccadilly", "pie" and "pizza".
        string prefix = "pi";
        Org.Apache.Lucene.Index.TermsEnum te = MultiTerms.GetTerms(reader, "body").GetEnumerator();
        te.SeekCeil(new BytesRef(prefix));
        do
        {
            string s = te.Term().Utf8ToString();
            if (s.StartsWith(prefix))
            {
                termsWithPrefix.Add(new Term("body", s));
            }
            else
            {
                break;
            }
        }
        while (te.Next() != null);
        query1builder.Add(termsWithPrefix.ToArray(new Term[0]));
        query2builder.Add(termsWithPrefix.ToArray(new Term[0]));
        ScoreDoc[] result;
        result = searcher.Search(query1builder.Build(), 1000).scoreDocs;
        AssertEquals(2, result.Length);
        result = searcher.Search(query2builder.Build(), 1000).scoreDocs;
        AssertEquals(0, result.Length);
        reader.Dispose();
        indexStore.Dispose();
    }
}