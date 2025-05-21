using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Document;
public class TestFeatureSort : LuceneTestCase
{
    public virtual void TestFeature()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy(Random().NextBoolean()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 30.1F));
        doc.Add(NewStringField("value", "30.1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 1.3F));
        doc.Add(NewStringField("value", "1.3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        StoredFields storedFields = searcher.StoredFields();
        Sort sort = new Sort(FeatureField.NewFeatureSort("field", "name"));
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(3, td.totalHits.Value());
        // numeric order
        AssertEquals("30.1", storedFields.Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("4.2", storedFields.Document(td.scoreDocs[1].doc)["value"]);
        AssertEquals("1.3", storedFields.Document(td.scoreDocs[2].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestFeatureMissing()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy(Random().NextBoolean()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 1.3F));
        doc.Add(NewStringField("value", "1.3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(FeatureField.NewFeatureSort("field", "name"));
        StoredFields storedFields = searcher.StoredFields();
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(3, td.totalHits.Value());
        // null is treated as 0
        AssertEquals("4.2", storedFields.Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("1.3", storedFields.Document(td.scoreDocs[1].doc)["value"]);
        AssertNull(storedFields.Document(td.scoreDocs[2].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestFeatureMissingFieldInSegment()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy(Random().NextBoolean()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        writer.AddDocument(doc);
        writer.Commit();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 1.3F));
        doc.Add(NewStringField("value", "1.3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(FeatureField.NewFeatureSort("field", "name"));
        StoredFields storedFields = searcher.StoredFields();
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(3, td.totalHits.Value());
        // null is treated as 0
        AssertEquals("4.2", storedFields.Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("1.3", storedFields.Document(td.scoreDocs[1].doc)["value"]);
        AssertNull(storedFields.Document(td.scoreDocs[2].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestFeatureMissingFeatureNameInSegment()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy(Random().NextBoolean()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "different_name", 0.5F));
        writer.AddDocument(doc);
        writer.Commit();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 1.3F));
        doc.Add(NewStringField("value", "1.3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(FeatureField.NewFeatureSort("field", "name"));
        StoredFields storedFields = searcher.StoredFields();
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(3, td.totalHits.Value());
        // null is treated as 0
        AssertEquals("4.2", storedFields.Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("1.3", storedFields.Document(td.scoreDocs[1].doc)["value"]);
        AssertNull(storedFields.Document(td.scoreDocs[2].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestFeatureMultipleMissing()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy(Random().NextBoolean()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 1.3F));
        doc.Add(NewStringField("value", "1.3", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(FeatureField.NewFeatureSort("field", "name"));
        StoredFields storedFields = searcher.StoredFields();
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 10, sort);
        AssertEquals(7, td.totalHits.Value());
        // null is treated as 0
        AssertEquals("4.2", storedFields.Document(td.scoreDocs[0].doc)["value"]);
        AssertEquals("1.3", storedFields.Document(td.scoreDocs[1].doc)["value"]);
        AssertNull(storedFields.Document(td.scoreDocs[2].doc)["value"]);
        AssertNull(storedFields.Document(td.scoreDocs[3].doc)["value"]);
        AssertNull(storedFields.Document(td.scoreDocs[4].doc)["value"]);
        AssertNull(storedFields.Document(td.scoreDocs[5].doc)["value"]);
        AssertNull(storedFields.Document(td.scoreDocs[6].doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    // This duel gives compareBottom and compareTop some coverage
    public virtual void TestDuelFloat()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(100);
        for (int d = 0; d < numDocs; ++d)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            if (Random().NextBoolean())
            {
                float f;
                do
                {
                    int freq = TestUtil.NextInt(Random(), 1, FeatureField.MAX_FREQ);
                    f = FeatureField.DecodeFeatureValue(freq);
                }
                while (f < Float.MIN_NORMAL);
                doc.Add(new NumericDocValuesField("float", Float.FloatToIntBits(f)));
                doc.Add(new FeatureField("feature", "foo", f));
            }

            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(r);
        TopDocs topDocs = null;
        TopDocs featureTopDocs = null;
        do
        {
            if (topDocs == null)
            {
                topDocs = searcher.Search(new MatchAllDocsQuery(), 10, new Sort(new SortField("float", SortField.Type.FLOAT, true)));
                featureTopDocs = searcher.Search(new MatchAllDocsQuery(), 10, new Sort(FeatureField.NewFeatureSort("feature", "foo")));
            }
            else
            {
                topDocs = searcher.SearchAfter(topDocs.scoreDocs[topDocs.scoreDocs.Length - 1], new MatchAllDocsQuery(), 10, new Sort(new SortField("float", SortField.Type.FLOAT, true)));
                featureTopDocs = searcher.SearchAfter(featureTopDocs.scoreDocs[featureTopDocs.scoreDocs.Length - 1], new MatchAllDocsQuery(), 10, new Sort(FeatureField.NewFeatureSort("feature", "foo")));
            }

            CheckHits.CheckEqual(new MatchAllDocsQuery(), topDocs.scoreDocs, featureTopDocs.scoreDocs);
        }
        while (topDocs.scoreDocs.Length > 0);
        r.Dispose();
        dir.Dispose();
    }
}