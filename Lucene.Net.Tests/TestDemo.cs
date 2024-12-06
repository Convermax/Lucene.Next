using Lucene.Analysis;
using Lucene.Analysis.Standard;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Util;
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

namespace Lucene;
public class TestDemo : LuceneTestCase
{
    public virtual void DoTestDemo()
    {
        string longTerm = "longtermlongtermlongtermlongtermlongtermlongtermlongtermlong" + "termlongtermlongtermlongtermlongtermlongtermlongtermlongterm" + "longtermlongtermlongterm";
        string text = "This is the text to be indexed. " + longTerm;
        System.IO.DirectoryInfo indexPath = Files.CreateTempDirectory("tempIndex");
        using (Lucene.Store.Directory dir = FSDirectory.Open(indexPath))
        {
            Analyzer analyzer = new StandardAnalyzer();
            using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(analyzer)))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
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
                    Lucene.Document.Document hitDoc = storedFields.Document(hits.scoreDocs[i].doc);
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