using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Misc.Documents;

public class TestLazyDocument : LuceneTestCase
{
    public readonly int NumDocs = AtLeast(10);
    public readonly string[] fields = new string[]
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
    public readonly int NumValues = AtLeast(100);
    public Directory dir;
    public override void Dispose()
    {
        if (null != dir)
        {
            try
            {
                dir.Dispose();
                dir = null;
            }
            catch (Exception)
            {
            }
        }

        base.Dispose();
    }

    public TestLazyDocument()
    {
        dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(analyzer));
        try
        {
            for (int docid = 0; docid < NumDocs; docid++)
            {
                Document d = new Document();
                d.Add(NewStringField("docid", "" + docid, Field.Store.Yes));
                d.Add(NewStringField("never_load", "fail", Field.Store.Yes));
                foreach (string f in fields)
                {
                    for (int val = 0; val < NumValues; val++)
                    {
                        d.Add(NewStringField(f, docid + "_" + f + "_" + val, Field.Store.Yes));
                    }
                }

                d.Add(NewStringField("load_later", "yes", Field.Store.Yes));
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
        int id = Random().NextInt(NumDocs);
        IndexReader reader = DirectoryReader.Open(dir);
        try
        {
            Query q = new TermQuery(new Term("docid", "" + id));
            IndexSearcher searcher = NewSearcher(reader);
            ScoreDoc[] hits = searcher.Search(q, 100).scoreDocs;
            AssertEquals("Too many docs", 1, hits.Length);
            LazyTestingStoredFieldVisitor visitor = new LazyTestingStoredFieldVisitor(new LazyDocument(reader, hits[0].doc), fields);
            reader.StoredFields().Document(hits[0].doc, visitor);
            Document d = visitor.doc;
            int numFieldValues = 0;
            Dictionary<string, int> fieldValueCounts = new Dictionary<string, int>();
            // at this point, all FIELDS should be Lazy and unrealized
            foreach (IIndexableField f in d)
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
                    LazyDocument.LazyField lf = (LazyDocument.LazyField)f;
                    AssertFalse(f.Name() + " is loaded", lf.HasBeenLoaded());
                }
            }

            if (Verbose)
                JavaSystem.Out.Println("numFieldValues == " + numFieldValues);
            AssertEquals("numFieldValues", 1 + (NumValues * fields.Length), numFieldValues);
            foreach (string subfieldName in fieldValueCounts.KeySet())
            {
                AssertEquals("fieldName count: " + subfieldName, NumValues, (int)fieldValueCounts[subfieldName]);
            }

            // pick a single field name to load a single value
            string fieldName = fields[Random().NextInt(fields.Length)];
            IIndexableField[] fieldValues = d.GetFields(fieldName);
            AssertEquals("#vals in field: " + fieldName, NumValues, fieldValues.Length);
            int valNum = Random().NextInt(fieldValues.Length);
            AssertEquals(id + "_" + fieldName + "_" + valNum, fieldValues[valNum].StringValue());
            // now every value of fieldName should be loaded
            foreach (IIndexableField f in d)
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
                    LazyDocument.LazyField lf = (LazyDocument.LazyField)f;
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
            foreach (IIndexableField f in d)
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
                    LazyDocument.LazyField lf = (LazyDocument.LazyField)f;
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
        public readonly Document doc = new Document();
        public readonly LazyDocument lazyDoc;
        public readonly HashSet<string> lazyFieldNames;
        internal LazyTestingStoredFieldVisitor(LazyDocument l, params string[] fields)
        {
            lazyDoc = l;
            lazyFieldNames = new HashSet<string>(Arrays.AsList(fields));
        }

        public override Status NeedsField(FieldInfo fieldInfo)
        {
            if (fieldInfo.name.Equals("docid"))
            {
                return Status.Yes;
            }
            else if (fieldInfo.name.Equals("never_load"))
            {
                return Status.No;
            }
            else
            {
                if (lazyFieldNames.Contains(fieldInfo.name))
                {
                    doc.Add(lazyDoc.GetField(fieldInfo));
                }
            }

            return Status.No;
        }

        public override void StringField(FieldInfo fieldInfo, string value)
        {
            FieldType ft = new FieldType(TextField.TypeStored);
            ft.SetStoreTermVectors(fieldInfo.HasTermVectors());
            ft.SetOmitNorms(fieldInfo.OmitsNorms());
            ft.SetIndexOptions(fieldInfo.GetIndexOptions());
            Objects.RequireNonNull(value, "String value should not be null");
            doc.Add(new Field(fieldInfo.name, value, ft));
        }
    }
}
