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
public class TestDateSort : LuceneTestCase
{
    private static readonly string TEXT_FIELD = "text";
    private static readonly string DATE_TIME_FIELD = "dateTime";
    private Org.Apache.Lucene.Store.Directory directory;
    private IndexReader reader;
    public override void SetUp()
    {
        base.SetUp();
        // Create an index writer.
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        // oldest doc:
        // Add the first document.  text = "Document 1"  dateTime = Oct 10 03:25:22 EDT 2007
        writer.AddDocument(CreateDocument("Document 1", 1192001122000L));
        // Add the second document.  text = "Document 2"  dateTime = Oct 10 03:25:26 EDT 2007
        writer.AddDocument(CreateDocument("Document 2", 1192001126000L));
        // Add the third document.  text = "Document 3"  dateTime = Oct 11 07:12:13 EDT 2007
        writer.AddDocument(CreateDocument("Document 3", 1192101133000L));
        // Add the fourth document.  text = "Document 4"  dateTime = Oct 11 08:02:09 EDT 2007
        writer.AddDocument(CreateDocument("Document 4", 1192104129000L));
        // latest doc:
        // Add the fifth document.  text = "Document 5"  dateTime = Oct 12 13:25:43 EDT 2007
        writer.AddDocument(CreateDocument("Document 5", 1192209943000L));
        reader = writer.GetReader();
        writer.Dispose();
    }

    public override void TearDown()
    {
        reader.Dispose();
        directory.Dispose();
        base.TearDown();
    }

    public virtual void TestReverseDateSort()
    {
        IndexSearcher searcher = NewSearcher(reader);
        Sort sort = new Sort(new SortField(DATE_TIME_FIELD, SortField.Type.STRING, true));
        Query query = new TermQuery(new Term(TEXT_FIELD, "document"));
        // Execute the search and process the search results.
        string[] actualOrder = new string[5];
        ScoreDoc[] hits = searcher.Search(query, 1000, sort).scoreDocs;
        StoredFields storedFields = searcher.StoredFields();
        for (int i = 0; i < hits.Length; i++)
        {
            Org.Apache.Lucene.Document.Document document = storedFields.Document(hits[i].doc);
            string text = document[TEXT_FIELD];
            actualOrder[i] = text;
        }

        // Set up the expected order (i.e. Document 5, 4, 3, 2, 1).
        string[] expectedOrder = new string[5];
        expectedOrder[0] = "Document 5";
        expectedOrder[1] = "Document 4";
        expectedOrder[2] = "Document 3";
        expectedOrder[3] = "Document 2";
        expectedOrder[4] = "Document 1";
        AssertEquals(Arrays.AsList(expectedOrder), DummyArrays.AsList(actualOrder));
    }

    private Org.Apache.Lucene.Document.Document CreateDocument(string text, long time)
    {
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        // Add the text field.
        Org.Apache.Lucene.Document.Field textField = NewTextField(TEXT_FIELD, text, Field.Store.YES);
        document.Add(textField);
        // Add the date/time field.
        string dateTimeString = DateTools.TimeToString(time, DateTools.Resolution.SECOND);
        Org.Apache.Lucene.Document.Field dateTimeField = NewStringField(DATE_TIME_FIELD, dateTimeString, Field.Store.YES);
        document.Add(dateTimeField);
        document.Add(new SortedDocValuesField(DATE_TIME_FIELD, NewBytesRef(dateTimeString)));
        return document;
    }
}