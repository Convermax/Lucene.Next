using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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

namespace Org.Apache.Lucene.Index;
public class TestReadOnlyIndex : LuceneTestCase
{
    private static readonly string longTerm = "longtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongterm";
    private static readonly string text = "This is the text to be indexed. " + longTerm;
    private static System.IO.DirectoryInfo indexPath;
    public static void BuildIndex()
    {
        indexPath = Files.CreateTempDirectory("readonlyindex").ToAbsolutePath();
        // borrows from TestDemo, but not important to keep in sync with demo
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Store.Directory directory = NewFSDirectory(indexPath);
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, analyzer);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("fieldname", text, Field.Store.YES));
        iwriter.AddDocument(doc);
        iwriter.Dispose();
        directory.Dispose();
        analyzer.Dispose();
    }

    public static void AfterClass()
    {
        indexPath = null;
    }

    public virtual void TestReadOnlyIndex()
    {
        RunWithRestrictedPermissions(this.DoTestReadOnlyIndex(), new RuntimePermission("*"), new PropertyPermission("*", "read"), new FilePermission(indexPath.ToString(), "read"), new FilePermission(indexPath.Resolve("-").ToString(), "read"));
    }

    private DummyVoid DoTestReadOnlyIndex()
    {
        Org.Apache.Lucene.Store.Directory dir = FSDirectory.Open(indexPath);
        IndexReader ireader = DirectoryReader.Open(dir);
        IndexSearcher isearcher = NewSearcher(ireader);
        AssertEquals(1, isearcher.Count(new TermQuery(new Term("fieldname", longTerm))));
        Query query = new TermQuery(new Term("fieldname", "text"));
        TopDocs hits = isearcher.Search(query, 1);
        AssertEquals(1, hits.totalHits.Value());
        // Iterate through the results:
        StoredFields storedFields = isearcher.StoredFields();
        for (int i = 0; i < hits.scoreDocs.Length; i++)
        {
            Org.Apache.Lucene.Document.Document hitDoc = storedFields.Document(hits.scoreDocs[i].doc);
            AssertEquals(text, hitDoc["fieldname"]);
        }

        // Test simple phrase query
        PhraseQuery phraseQuery = new PhraseQuery("fieldname", "to", "be");
        AssertEquals(1, isearcher.Count(phraseQuery));
        ireader.Dispose();
        // void
        return null;
    }
}