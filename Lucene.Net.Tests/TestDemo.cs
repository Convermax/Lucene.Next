using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Standard;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene;
public class TestDemo : LuceneTestCase
{
    public virtual void TestDemo()
    {
        string longTerm = "longtermlongtermlongtermlongtermlongtermlongtermlongtermlong" + "termlongtermlongtermlongtermlongtermlongtermlongtermlongterm" + "longtermlongtermlongterm";
        string text = "This is the text to be indexed. " + longTerm;
        System.IO.DirectoryInfo indexPath = Files.CreateTempDirectory("tempIndex");
        using (Org.Apache.Lucene.Store.Directory dir = FSDirectory.Open(indexPath))
        {
            Analyzer analyzer = new StandardAnalyzer();
            using (Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(analyzer)))
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewTextField("fieldname", text, Field.Store.YES));
                iw.AddDocument(doc);
            }

            // Now search the index.
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                AssertEquals(1, searcher.Count(new TermQuery(new Term("fieldname", longTerm))));
                Query query = new TermQuery(new Term("fieldname", "text"));
                TopDocs hits = searcher.Search(query, 1);
                AssertEquals(1, hits.totalHits.Value());
                // Iterate through the results.
                StoredFields storedFields = searcher.StoredFields();
                for (int i = 0; i < hits.scoreDocs.Length; i++)
                {
                    Org.Apache.Lucene.Document.Document hitDoc = storedFields.Document(hits.scoreDocs[i].doc);
                    AssertEquals(text, hitDoc["fieldname"]);
                }

                // Test simple phrase query.
                PhraseQuery phraseQuery = new PhraseQuery("fieldname", "to", "be");
                AssertEquals(1, searcher.Count(phraseQuery));
            }
        }

        IOUtils.Rm(indexPath);
    }
}