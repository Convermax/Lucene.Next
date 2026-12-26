using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

using IDictionary = Lucene.Search.Spell.IDictionary;

namespace Lucene.Search.Suggest;

public class TestDocumentValueSourceDictionary : LuceneTestCase
{
    internal static readonly string FieldName = "f1";
    internal static readonly string WeightFieldName1 = "w1";
    internal static readonly string WeightFieldName2 = "w2";
    internal static readonly string WeightFieldName3 = "w3";
    internal static readonly string PayloadFieldName = "p1";
    internal static readonly string ContextsFieldName = "c1";

    public virtual void TestValueSourceEmptyReader()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        // Make sure the index is created?
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        writer.Commit();
        writer.Dispose();
        IndexReader ir = DirectoryReader.Open(dir);
        IDictionary dictionary = new DocumentValueSourceDictionary(ir, FieldName, LongValuesSource.Constant(10), PayloadFieldName);
        IInputIterator inputIterator = dictionary.GetEntryIterator();

        AssertNull(inputIterator.Next());
        AssertEquals(inputIterator.Weight(), 0);
        AssertNull(inputIterator.Payload());

        IOUtils.Dispose(ir, analyzer, dir);
    }

    public virtual void TestLongValuesSourceEmptyReader()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        // Make sure the index is created?
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        writer.Commit();
        writer.Dispose();
        IndexReader ir = DirectoryReader.Open(dir);
        IDictionary dictionary = new DocumentValueSourceDictionary(ir, FieldName, LongValuesSource.Constant(10), PayloadFieldName);
        IInputIterator inputIterator = dictionary.GetEntryIterator();

        AssertNull(inputIterator.Next());
        AssertEquals(inputIterator.Weight(), 0);
        AssertNull(inputIterator.Payload());

        IOUtils.Dispose(ir, analyzer, dir);
    }

    public virtual void TestValueSourceBasic()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Dictionary<string, Document> docs = GenerateIndexDocuments(AtLeast(100));
        foreach (Document doc in docs.Values())
        {
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.Dispose();

        IndexReader ir = DirectoryReader.Open(dir);
        LongValuesSource s = Sum(WeightFieldName1, WeightFieldName2, WeightFieldName3);
        IDictionary dictionary = new DocumentValueSourceDictionary(ir, FieldName, s, PayloadFieldName);
        IInputIterator inputIterator = dictionary.GetEntryIterator();
        BytesRef f;
        while ((f = inputIterator.Next()) != null)
        {
            Document doc = docs.RemoveAt(f.Utf8ToString());
            long w1 = doc.GetField(WeightFieldName1).NumericValue.LongValue;
            long w2 = doc.GetField(WeightFieldName2).NumericValue.LongValue;
            long w3 = doc.GetField(WeightFieldName3).NumericValue.LongValue;
            AssertTrue(f.Equals(new BytesRef(doc.Get(FieldName))));
            AssertEquals(inputIterator.Weight(), (w1 + w2 + w3));
            IIndexableField payloadField = doc.GetField(PayloadFieldName);
            if (payloadField == null)
                AssertTrue(inputIterator.Payload().Length == 0);
            else
                AssertEquals(inputIterator.Payload(), payloadField.BinaryValue);
        }

        AssertTrue(docs.IsEmpty());
        IOUtils.Dispose(ir, analyzer, dir);
    }

    private static LongValuesSource Sum(params string[] fields)
    {
        LongValuesSource[] sources = new LongValuesSource[fields.Length];
        for (int i = 0; i < fields.Length; i++)
        {
            sources[i] = LongValuesSource.FromLongField(fields[i]);
        }

        return new AnonymousLongValuesSource(fields, sources);
    }

    private sealed class AnonymousLongValuesSource(string[] fields, LongValuesSource[] sources) : LongValuesSource
    {
        public override LongValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            LongValues[] values = new LongValues[fields.Length];
            for (int i = 0; i < sources.Length; i++)
            {
                values[i] = sources[i].GetValues(ctx, scores);
            }

            return new AnonymousLongValues(values);
        }

        private sealed class AnonymousLongValues(LongValues[] values) : LongValues
        {
            public override long LongValue()
            {
                long v = 0;
                foreach (LongValues value in values)
                {
                    v += value.LongValue();
                }

                return v;
            }

            public override bool AdvanceExact(int doc)
            {
                bool v = true;
                foreach (LongValues value in values)
                {
                    v &= value.AdvanceExact(doc);
                }

                return v;
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }

        public override bool NeedsScores()
        {
            return false;
        }

        public override int GetHashCode()
        {
            return 0;
        }

        public override bool Equals(object obj)
        {
            return false;
        }

        public override string ToString()
        {
            return null;
        }

        public override LongValuesSource Rewrite(IndexSearcher searcher)
        {
            return this;
        }
    }

    public virtual void TestLongValuesSourceBasic()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Dictionary<string, Document> docs = GenerateIndexDocuments(AtLeast(100));
        foreach (Document doc in docs.Values())
        {
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.Dispose();

        IndexReader ir = DirectoryReader.Open(dir);
        LongValuesSource sumValueSource = Sum(WeightFieldName1, WeightFieldName2, WeightFieldName3);
        IDictionary dictionary = new DocumentValueSourceDictionary(ir, FieldName, sumValueSource, PayloadFieldName);
        IInputIterator inputIterator = dictionary.GetEntryIterator();
        BytesRef f;
        while ((f = inputIterator.Next()) != null)
        {
            Document doc = docs.RemoveAt(f.Utf8ToString());
            long w1 = doc.GetField(WeightFieldName1).NumericValue.LongValue;
            long w2 = doc.GetField(WeightFieldName2).NumericValue.LongValue;
            long w3 = doc.GetField(WeightFieldName3).NumericValue.LongValue;
            AssertTrue(f.Equals(new BytesRef(doc.Get(FieldName))));
            AssertEquals(inputIterator.Weight(), (w1 + w2 + w3));
            IIndexableField payloadField = doc.GetField(PayloadFieldName);
            if (payloadField == null)
                AssertTrue(inputIterator.Payload().Length == 0);
            else
                AssertEquals(inputIterator.Payload(), payloadField.BinaryValue);
        }

        AssertTrue(docs.IsEmpty());
        IOUtils.Dispose(ir, analyzer, dir);
    }

    public virtual void TestValueSourceWithContext()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Dictionary<string, Document> docs = GenerateIndexDocuments(AtLeast(100));
        foreach (Document doc in docs.Values())
        {
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.Dispose();

        IndexReader ir = DirectoryReader.Open(dir);
        LongValuesSource s = Sum(WeightFieldName1, WeightFieldName2, WeightFieldName3);
        IDictionary dictionary = new DocumentValueSourceDictionary(ir, FieldName, s, PayloadFieldName, ContextsFieldName);
        IInputIterator inputIterator = dictionary.GetEntryIterator();
        BytesRef f;
        while ((f = inputIterator.Next()) != null)
        {
            Document doc = docs.RemoveAt(f.Utf8ToString());
            long w1 = doc.GetField(WeightFieldName1).NumericValue.LongValue;
            long w2 = doc.GetField(WeightFieldName2).NumericValue.LongValue;
            long w3 = doc.GetField(WeightFieldName3).NumericValue.LongValue;
            AssertTrue(f.Equals(new BytesRef(doc.Get(FieldName))));
            AssertEquals(inputIterator.Weight(), (w1 + w2 + w3));
            IIndexableField payloadField = doc.GetField(PayloadFieldName);
            if (payloadField == null)
                AssertTrue(inputIterator.Payload().Length == 0);
            else
                AssertEquals(inputIterator.Payload(), payloadField.BinaryValue);
            HashSet<BytesRef> originalCtxs = new HashSet<BytesRef>();
            foreach (IIndexableField ctxf in doc.GetFields(ContextsFieldName))
            {
                originalCtxs.Add(ctxf.BinaryValue);
            }

            AssertEquals(originalCtxs, inputIterator.Contexts());
        }

        AssertTrue(docs.IsEmpty());
        IOUtils.Dispose(ir, analyzer, dir);
    }

    public virtual void TestLongValuesSourceWithContext()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Dictionary<string, Document> docs = GenerateIndexDocuments(AtLeast(100));
        foreach (Document doc in docs.Values())
        {
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.Dispose();

        IndexReader ir = DirectoryReader.Open(dir);
        LongValuesSource sumValues = Sum(WeightFieldName1, WeightFieldName2, WeightFieldName3);
        IDictionary dictionary = new DocumentValueSourceDictionary(ir, FieldName, sumValues, PayloadFieldName, ContextsFieldName);
        IInputIterator inputIterator = dictionary.GetEntryIterator();
        BytesRef f;
        while ((f = inputIterator.Next()) != null)
        {
            Document doc = docs.RemoveAt(f.Utf8ToString());
            long w1 = doc.GetField(WeightFieldName1).NumericValue.LongValue;
            long w2 = doc.GetField(WeightFieldName2).NumericValue.LongValue;
            long w3 = doc.GetField(WeightFieldName3).NumericValue.LongValue;
            AssertTrue(f.Equals(new BytesRef(doc.Get(FieldName))));
            AssertEquals(inputIterator.Weight(), (w1 + w2 + w3));
            IIndexableField payloadField = doc.GetField(PayloadFieldName);
            if (payloadField == null)
                AssertTrue(inputIterator.Payload().Length == 0);
            else
                AssertEquals(inputIterator.Payload(), payloadField.BinaryValue);
            HashSet<BytesRef> originalCtxs = new HashSet<BytesRef>();
            foreach (IIndexableField ctxf in doc.GetFields(ContextsFieldName))
            {
                originalCtxs.Add(ctxf.BinaryValue);
            }

            AssertEquals(originalCtxs, inputIterator.Contexts());
        }

        AssertTrue(docs.IsEmpty());
        IOUtils.Dispose(ir, analyzer, dir);
    }

    public virtual void TestValueSourceWithoutPayload()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Dictionary<string, Document> docs = GenerateIndexDocuments(AtLeast(100));
        foreach (Document doc in docs.Values())
        {
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.Dispose();

        IndexReader ir = DirectoryReader.Open(dir);
        LongValuesSource s = Sum(WeightFieldName1, WeightFieldName2, WeightFieldName3);
        IDictionary dictionary = new DocumentValueSourceDictionary(ir, FieldName, s);
        IInputIterator inputIterator = dictionary.GetEntryIterator();
        BytesRef f;
        while ((f = inputIterator.Next()) != null)
        {
            Document doc = docs.RemoveAt(f.Utf8ToString());
            long w1 = doc.GetField(WeightFieldName1).NumericValue.LongValue;
            long w2 = doc.GetField(WeightFieldName2).NumericValue.LongValue;
            long w3 = doc.GetField(WeightFieldName3).NumericValue.LongValue;
            AssertTrue(f.Equals(new BytesRef(doc.Get(FieldName))));
            AssertEquals(inputIterator.Weight(), (w1 + w2 + w3));
            AssertNull(inputIterator.Payload());
        }

        AssertTrue(docs.IsEmpty());
        IOUtils.Dispose(ir, analyzer, dir);
    }

    public virtual void TestLongValuesSourceWithoutPayload()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Dictionary<string, Document> docs = GenerateIndexDocuments(AtLeast(100));
        foreach (Document doc in docs.Values())
        {
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.Dispose();

        IndexReader ir = DirectoryReader.Open(dir);
        LongValuesSource sumValues = Sum(WeightFieldName1, WeightFieldName2, WeightFieldName3);
        IDictionary dictionary = new DocumentValueSourceDictionary(ir, FieldName, sumValues);
        IInputIterator inputIterator = dictionary.GetEntryIterator();
        BytesRef f;
        while ((f = inputIterator.Next()) != null)
        {
            Document doc = docs.RemoveAt(f.Utf8ToString());
            long w1 = doc.GetField(WeightFieldName1).NumericValue.LongValue;
            long w2 = doc.GetField(WeightFieldName2).NumericValue.LongValue;
            long w3 = doc.GetField(WeightFieldName3).NumericValue.LongValue;
            AssertTrue(f.Equals(new BytesRef(doc.Get(FieldName))));
            AssertEquals(inputIterator.Weight(), (w1 + w2 + w3));
            AssertNull(inputIterator.Payload());
        }

        AssertTrue(docs.IsEmpty());
        IOUtils.Dispose(ir, analyzer, dir);
    }

    public virtual void TestValueSourceWithDeletions()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Dictionary<string, Document> docs = GenerateIndexDocuments(AtLeast(100));
        Random rand = Random();
        IList<string> termsToDel = new List<string>();
        foreach (Document doc in docs.Values())
        {
            if (rand.NextBoolean() && termsToDel.Count < docs.Count - 1)
            {
                termsToDel.Add(doc.Get(FieldName));
            }

            writer.AddDocument(doc);
        }

        writer.Commit();

        Term[] delTerms = new Term[termsToDel.Count];
        for (int i = 0; i < termsToDel.Count; i++)
        {
            delTerms[i] = new Term(FieldName, termsToDel[i]);
        }

        foreach (Term delTerm in delTerms)
        {
            writer.DeleteDocuments(delTerm);
        }

        writer.Commit();
        writer.Dispose();

        foreach (string termToDel in termsToDel)
        {
            AssertTrue(null != docs.RemoveAt(termToDel));
        }

        IndexReader ir = DirectoryReader.Open(dir);
        AssertTrue("NumDocs should be > 0 but was " + ir.NumDocs, ir.NumDocs > 0);
        AssertEquals(ir.NumDocs, docs.Count);
        LongValuesSource s = Sum(WeightFieldName1, WeightFieldName2);
        IDictionary dictionary = new DocumentValueSourceDictionary(ir, FieldName, s, PayloadFieldName);
        IInputIterator inputIterator = dictionary.GetEntryIterator();
        BytesRef f;
        while ((f = inputIterator.Next()) != null)
        {
            Document doc = docs.RemoveAt(f.Utf8ToString());
            long w1 = doc.GetField(WeightFieldName1).NumericValue.LongValue;
            long w2 = doc.GetField(WeightFieldName2).NumericValue.LongValue;
            AssertTrue(f.Equals(new BytesRef(doc.Get(FieldName))));
            AssertEquals(inputIterator.Weight(), w2 + w1);
            IIndexableField payloadField = doc.GetField(PayloadFieldName);
            if (payloadField == null)
                AssertTrue(inputIterator.Payload().Length == 0);
            else
                AssertEquals(inputIterator.Payload(), payloadField.BinaryValue);
        }

        AssertTrue(docs.IsEmpty());
        IOUtils.Dispose(ir, analyzer, dir);
    }

    public virtual void TestLongValuesSourceWithDeletions()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Dictionary<string, Document> docs = GenerateIndexDocuments(AtLeast(100));
        Random rand = Random();
        IList<string> termsToDel = new List<string>();
        foreach (Document doc in docs.Values())
        {
            if (rand.NextBoolean() && termsToDel.Count < docs.Count - 1)
            {
                termsToDel.Add(doc.Get(FieldName));
            }

            writer.AddDocument(doc);
        }

        writer.Commit();

        Term[] delTerms = new Term[termsToDel.Count];
        for (int i = 0; i < termsToDel.Count; i++)
        {
            delTerms[i] = new Term(FieldName, termsToDel[i]);
        }

        foreach (Term delTerm in delTerms)
        {
            writer.DeleteDocuments(delTerm);
        }

        writer.Commit();
        writer.Dispose();

        foreach (string termToDel in termsToDel)
        {
            AssertTrue(null != docs.RemoveAt(termToDel));
        }

        IndexReader ir = DirectoryReader.Open(dir);
        AssertTrue("NumDocs should be > 0 but was " + ir.NumDocs, ir.NumDocs > 0);
        AssertEquals(ir.NumDocs, docs.Count);
        LongValuesSource sumValues = Sum(WeightFieldName1, WeightFieldName2);
        IDictionary dictionary = new DocumentValueSourceDictionary(ir, FieldName, sumValues, PayloadFieldName);
        IInputIterator inputIterator = dictionary.GetEntryIterator();
        BytesRef f;
        while ((f = inputIterator.Next()) != null)
        {
            Document doc = docs.RemoveAt(f.Utf8ToString());
            long w1 = doc.GetField(WeightFieldName1).NumericValue.LongValue;
            long w2 = doc.GetField(WeightFieldName2).NumericValue.LongValue;
            AssertTrue(f.Equals(new BytesRef(doc.Get(FieldName))));
            AssertEquals(inputIterator.Weight(), w2 + w1);
            IIndexableField payloadField = doc.GetField(PayloadFieldName);
            if (payloadField == null)
                AssertTrue(inputIterator.Payload().Length == 0);
            else
                AssertEquals(inputIterator.Payload(), payloadField.BinaryValue);
        }

        AssertTrue(docs.IsEmpty());
        IOUtils.Dispose(ir, analyzer, dir);
    }

    public virtual void TestWithValueSource()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Dictionary<string, Document> docs = GenerateIndexDocuments(AtLeast(100));
        foreach (Document doc in docs.Values())
        {
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.Dispose();

        IndexReader ir = DirectoryReader.Open(dir);
        IDictionary dictionary = new DocumentValueSourceDictionary(ir, FieldName, LongValuesSource.Constant(10), PayloadFieldName);
        IInputIterator inputIterator = dictionary.GetEntryIterator();
        BytesRef f;
        while ((f = inputIterator.Next()) != null)
        {
            Document doc = docs.RemoveAt(f.Utf8ToString());
            AssertTrue(f.Equals(new BytesRef(doc.Get(FieldName))));
            AssertEquals(inputIterator.Weight(), 10);
            IIndexableField payloadField = doc.GetField(PayloadFieldName);
            if (payloadField == null)
                AssertTrue(inputIterator.Payload().Length == 0);
            else
                AssertEquals(inputIterator.Payload(), payloadField.BinaryValue);
        }

        AssertTrue(docs.IsEmpty());
        IOUtils.Dispose(ir, analyzer, dir);
    }

    public virtual void TestWithLongValuesSource()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Dictionary<string, Document> docs = GenerateIndexDocuments(AtLeast(100));
        foreach (Document doc in docs.Values())
        {
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.Dispose();

        IndexReader ir = DirectoryReader.Open(dir);
        IDictionary dictionary = new DocumentValueSourceDictionary(ir, FieldName, LongValuesSource.Constant(10), PayloadFieldName);
        IInputIterator inputIterator = dictionary.GetEntryIterator();
        BytesRef f;
        while ((f = inputIterator.Next()) != null)
        {
            Document doc = docs.RemoveAt(f.Utf8ToString());
            AssertTrue(f.Equals(new BytesRef(doc.Get(FieldName))));
            AssertEquals(inputIterator.Weight(), 10);
            IIndexableField payloadField = doc.GetField(PayloadFieldName);
            if (payloadField == null)
                AssertTrue(inputIterator.Payload().Length == 0);
            else
                AssertEquals(inputIterator.Payload(), payloadField.BinaryValue);
        }

        AssertTrue(docs.IsEmpty());
        IOUtils.Dispose(ir, analyzer, dir);
    }

    private Dictionary<string, Document> GenerateIndexDocuments(int ndocs)
    {
        Dictionary<string, Document> docs = new Dictionary<string, Document>();
        for (int i = 0; i < ndocs; i++)
        {
            Field field = new TextField(FieldName, "field_" + i, Field.Store.Yes);
            Field weight1 = new NumericDocValuesField(WeightFieldName1, 10 + i);
            Field weight2 = new NumericDocValuesField(WeightFieldName2, 20 + i);
            Field weight3 = new NumericDocValuesField(WeightFieldName3, 30 + i);
            Field contexts = new StoredField(ContextsFieldName, new BytesRef("ctx_" + i + "_0"));
            Document doc = new Document();
            doc.Add(field);
            // even if payload is not required usually have it
            if (Usually())
            {
                Field payload = new StoredField(PayloadFieldName, new BytesRef("payload_" + i));
                doc.Add(payload);
            }

            doc.Add(weight1);
            doc.Add(weight2);
            doc.Add(weight3);
            doc.Add(contexts);
            for (int j = 1; j < AtLeast(3); j++)
            {
                contexts.SetBytesValue(new BytesRef("ctx_" + i + "_" + j));
                doc.Add(contexts);
            }

            docs.Put(field.StringValue, doc);
        }

        return docs;
    }
}
