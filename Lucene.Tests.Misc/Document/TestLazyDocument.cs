using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using J2N;
using J2N.Collections;
using J2N.IO;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading;
using J2N.Threading.Atomic;
using Lucene;
using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Misc.Document;
public class TestLazyDocument : LuceneTestCase
{
    public readonly int NUM_DOCS = AtLeast(10);
    public readonly string[] FIELDS = new string[]
    {
        "a",
        "b",
        "c",
        "d",
        "e",
        "f",
        "g",
        "h",
        "i",
        "j",
        "k"
    };
    public readonly int NUM_VALUES = AtLeast(100);
    public Lucene.Store.Directory dir;
    public override void Dispose()
    {
        if (null != dir)
        {
            try
            {
                dir.Dispose();
                dir = null;
            }
            catch (Exception _)
            {
            }
        }

        base.Dispose();
    }

    public TestLazyDocument()
    {
        dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer));
        try
        {
            for (int docid = 0; docid < NUM_DOCS; docid++)
            {
                Lucene.Document.Document d = new Lucene.Document.Document();
                d.Add(NewStringField("docid", "" + docid, Field.Store.YES));
                d.Add(NewStringField("never_load", "fail", Field.Store.YES));
                foreach (string f in FIELDS)
                {
                    for (int val = 0; val < NUM_VALUES; val++)
                    {
                        d.Add(NewStringField(f, docid + "_" + f + "_" + val, Field.Store.YES));
                    }
                }

                d.Add(NewStringField("load_later", "yes", Field.Store.YES));
                writer.AddDocument(d);
            }
        }
        finally
        {
            writer.Dispose();
        }
    }

    public virtual void TestLazy()
    {
        int id = Random().NextInt(NUM_DOCS);
        IndexReader reader = DirectoryReader.Open(dir);
        try
        {
            Query q = new TermQuery(new Term("docid", "" + id));
            IndexSearcher searcher = NewSearcher(reader);
            ScoreDoc[] hits = searcher.Search(q, 100).scoreDocs;
            AssertEquals("Too many docs", 1, hits.Length);
            LazyTestingStoredFieldVisitor visitor = new LazyTestingStoredFieldVisitor(new LazyDocument(reader, hits[0].doc), FIELDS);
            reader.StoredFields().Document(hits[0].doc, visitor);
            Lucene.Document.Document d = visitor.doc;
            int numFieldValues = 0;
            Dictionary<string, int> fieldValueCounts = new Dictionary<string, int>();
            // at this point, all FIELDS should be Lazy and unrealized
            foreach (IndexableField f in d)
            {
                numFieldValues++;
                if (f.Name().Equals("never_load"))
                {
                    Fail("never_load was loaded");
                }

                if (f.Name().Equals("load_later"))
                {
                    Fail("load_later was loaded on first pass");
                }

                if (f.Name().Equals("docid"))
                {
                    AssertFalse(f.Name(), f is LazyDocument.LazyField);
                }
                else
                {
                    int count = fieldValueCounts.ContainsKey(f.Name()) ? fieldValueCounts[f.Name()] : 0;
                    count++;
                    fieldValueCounts.Put(f.Name(), count);
                    AssertTrue(f.Name() + " is " + f.GetType(), f is LazyDocument.LazyField);
                    LazyDocument.LazyField lf = (LazyDocument.LazyField)(f);
                    AssertFalse(f.Name() + " is loaded", lf.HasBeenLoaded());
                }
            }

            if (VERBOSE)
                DummySystem.@out.Println("numFieldValues == " + numFieldValues);
            AssertEquals("numFieldValues", 1 + (NUM_VALUES * FIELDS.Length), numFieldValues);
            foreach (string subfieldName in fieldValueCounts.KeySet())
            {
                AssertEquals("fieldName count: " + subfieldName, NUM_VALUES, (int)(fieldValueCounts[subfieldName]));
            }

            // pick a single field name to load a single value
            string fieldName = FIELDS[Random().NextInt(FIELDS.Length)];
            IndexableField[] fieldValues = d.GetFields(fieldName);
            AssertEquals("#vals in field: " + fieldName, NUM_VALUES, fieldValues.Length);
            int valNum = Random().NextInt(fieldValues.Length);
            AssertEquals(id + "_" + fieldName + "_" + valNum, fieldValues[valNum].StringValue());
            // now every value of fieldName should be loaded
            foreach (IndexableField f in d)
            {
                if (f.Name().Equals("never_load"))
                {
                    Fail("never_load was loaded");
                }

                if (f.Name().Equals("load_later"))
                {
                    Fail("load_later was loaded too soon");
                }

                if (f.Name().Equals("docid"))
                {
                    AssertFalse(f.Name(), f is LazyDocument.LazyField);
                }
                else
                {
                    AssertTrue(f.Name() + " is " + f.GetType(), f is LazyDocument.LazyField);
                    LazyDocument.LazyField lf = (LazyDocument.LazyField)(f);
                    AssertEquals(f.Name() + " is loaded?", lf.Name().Equals(fieldName), lf.HasBeenLoaded());
                }
            }

            // use the same LazyDoc to ask for one more lazy field
            visitor = new LazyTestingStoredFieldVisitor(new LazyDocument(reader, hits[0].doc), "load_later");
            reader.StoredFields().Document(hits[0].doc, visitor);
            d = visitor.doc;
            // ensure we have all the values we expect now, and that
            // adding one more lazy field didn't "unload" the existing LazyField's
            // we already loaded.
            foreach (IndexableField f in d)
            {
                if (f.Name().Equals("never_load"))
                {
                    Fail("never_load was loaded");
                }

                if (f.Name().Equals("docid"))
                {
                    AssertFalse(f.Name(), f is LazyDocument.LazyField);
                }
                else
                {
                    AssertTrue(f.Name() + " is " + f.GetType(), f is LazyDocument.LazyField);
                    LazyDocument.LazyField lf = (LazyDocument.LazyField)(f);
                    AssertEquals(f.Name() + " is loaded?", lf.Name().Equals(fieldName), lf.HasBeenLoaded());
                }
            }

            // even the underlying doc shouldn't have never_load
            AssertNull("never_load was loaded in wrapped doc", visitor.lazyDoc.GetDocument().GetField("never_load"));
        }
        finally
        {
            reader.Dispose();
        }
    }

    private class LazyTestingStoredFieldVisitor : StoredFieldVisitor
    {
        public readonly Lucene.Document.Document doc = new Lucene.Document.Document();
        public readonly LazyDocument lazyDoc;
        public readonly HashSet<string> lazyFieldNames;
        internal LazyTestingStoredFieldVisitor(LazyDocument l, params string[] fields)
        {
            lazyDoc = l;
            lazyFieldNames = new HashSet<string>(DummyArrays.AsList(fields));
        }

        public override Status NeedsField(FieldInfo fieldInfo)
        {
            if (fieldInfo.name.Equals("docid"))
            {
                return Status.YES;
            }
            else if (fieldInfo.name.Equals("never_load"))
            {
                return Status.NO;
            }
            else
            {
                if (lazyFieldNames.Contains(fieldInfo.name))
                {
                    doc.Add(lazyDoc.GetField(fieldInfo));
                }
            }

            return Status.NO;
        }

        public override void StringField(FieldInfo fieldInfo, string value)
        {
            FieldType ft = new FieldType(TextField.TYPE_STORED);
            ft.SetStoreTermVectors(fieldInfo.HasTermVectors());
            ft.SetOmitNorms(fieldInfo.OmitsNorms());
            ft.SetIndexOptions(fieldInfo.GetIndexOptions());
            Objects.RequireNonNull(value, "String value should not be null");
            doc.Add(new Lucene.Document.Field(fieldInfo.name, value, ft));
        }
    }
}