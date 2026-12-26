using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

using IDictionary = Lucene.Search.Spell.IDictionary;

namespace Lucene.Search.Suggest;

// See: https://issues.apache.org/jira/browse/SOLR-12028 Tests cannot remove files on Windows
// machines occasionally
public class TestDocumentDictionary : LuceneTestCase
{
    internal static readonly string FieldName = "f1";
    internal static readonly string WeightFieldName = "w1";
    internal static readonly string PayloadFieldName = "p1";
    internal static readonly string ContextFieldName = "c1";

    public virtual void TestEmptyReader()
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
        IDictionary dictionary = new DocumentDictionary(ir, FieldName, WeightFieldName, PayloadFieldName);
        IInputIterator inputIterator = dictionary.GetEntryIterator();

        AssertNull(inputIterator.Next());
        AssertEquals(inputIterator.Weight(), 0);
        AssertNull(inputIterator.Payload());

        IOUtils.Dispose(ir, analyzer, dir);
    }

    public virtual void TestBasic()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        KeyValuePair<IList<string>, Dictionary<string, Document>> res = GenerateIndexDocuments(AtLeast(1000), false);
        Dictionary<string, Document> docs = res.Value;
        IList<string> invalidDocTerms = res.Key;
        foreach (Document doc in docs.Values())
        {
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.Dispose();
        IndexReader ir = DirectoryReader.Open(dir);
        IDictionary dictionary = new DocumentDictionary(ir, FieldName, WeightFieldName, PayloadFieldName);
        IInputIterator inputIterator = dictionary.GetEntryIterator();
        BytesRef f;
        while ((f = inputIterator.Next()) != null)
        {
            Document doc = docs.RemoveAt(f.Utf8ToString());
            AssertTrue(f.Equals(new BytesRef(doc.Get(FieldName))));
            IIndexableField weightField = doc.GetField(WeightFieldName);
            AssertEquals(inputIterator.Weight(), (weightField != null) ? weightField.NumericValue.LongValue : 0);
            IIndexableField payloadField = doc.GetField(PayloadFieldName);
            if (payloadField == null)
                AssertTrue(inputIterator.Payload().Length == 0);
            else
                AssertEquals(inputIterator.Payload(), payloadField.BinaryValue);
        }

        foreach (string invalidTerm in invalidDocTerms)
        {
            AssertNotNull(docs.RemoveAt(invalidTerm));
        }

        AssertTrue(docs.IsEmpty());

        IOUtils.Dispose(ir, analyzer, dir);
    }

    public virtual void TestWithOptionalPayload()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);

        // Create a document that is missing the payload field
        Document doc = new Document();
        Field field = new TextField(FieldName, "some field", Field.Store.Yes);
        doc.Add(field);
        // do not store the payload or the contexts
        Field weight = new NumericDocValuesField(WeightFieldName, 100);
        doc.Add(weight);
        writer.AddDocument(doc);
        writer.Commit();
        writer.Dispose();
        IndexReader ir = DirectoryReader.Open(dir);

        // Even though the payload field is missing, the dictionary iterator should not skip the
        // document
        // because the payload field is optional.
        IDictionary dictionaryOptionalPayload = new DocumentDictionary(ir, FieldName, WeightFieldName, PayloadFieldName);
        IInputIterator inputIterator = dictionaryOptionalPayload.GetEntryIterator();
        BytesRef f = inputIterator.Next();
        AssertTrue(f.Equals(new BytesRef(doc.Get(FieldName))));
        IIndexableField weightField = doc.GetField(WeightFieldName);
        AssertEquals(inputIterator.Weight(), weightField.NumericValue.LongValue);
        IIndexableField payloadField = doc.GetField(PayloadFieldName);
        AssertNull(payloadField);
        AssertTrue(inputIterator.Payload().Length == 0);
        IOUtils.Dispose(ir, analyzer, dir);
    }

    public virtual void TestWithoutPayload()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        KeyValuePair<IList<string>, Dictionary<string, Document>> res = GenerateIndexDocuments(AtLeast(1000), false);
        Dictionary<string, Document> docs = res.Value;
        IList<string> invalidDocTerms = res.Key;
        foreach (Document doc in docs.Values())
        {
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.Dispose();
        IndexReader ir = DirectoryReader.Open(dir);
        IDictionary dictionary = new DocumentDictionary(ir, FieldName, WeightFieldName);
        IInputIterator inputIterator = dictionary.GetEntryIterator();
        BytesRef f;
        while ((f = inputIterator.Next()) != null)
        {
            Document doc = docs.RemoveAt(f.Utf8ToString());
            AssertTrue(f.Equals(new BytesRef(doc.Get(FieldName))));
            IIndexableField weightField = doc.GetField(WeightFieldName);
            AssertEquals(inputIterator.Weight(), (weightField != null) ? weightField.NumericValue.LongValue : 0);
            AssertNull(inputIterator.Payload());
        }

        foreach (string invalidTerm in invalidDocTerms)
        {
            AssertNotNull(docs.RemoveAt(invalidTerm));
        }

        AssertTrue(docs.IsEmpty());

        IOUtils.Dispose(ir, analyzer, dir);
    }

    public virtual void TestWithContexts()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        KeyValuePair<IList<string>, Dictionary<string, Document>> res = GenerateIndexDocuments(AtLeast(1000), true);
        Dictionary<string, Document> docs = res.Value;
        IList<string> invalidDocTerms = res.Key;
        foreach (Document doc in docs.Values())
        {
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.Dispose();
        IndexReader ir = DirectoryReader.Open(dir);
        IDictionary dictionary = new DocumentDictionary(ir, FieldName, WeightFieldName, PayloadFieldName, ContextFieldName);
        IInputIterator inputIterator = dictionary.GetEntryIterator();
        BytesRef f;
        while ((f = inputIterator.Next()) != null)
        {
            Document doc = docs.RemoveAt(f.Utf8ToString());
            AssertTrue(f.Equals(new BytesRef(doc.Get(FieldName))));
            IIndexableField weightField = doc.GetField(WeightFieldName);
            AssertEquals(inputIterator.Weight(), (weightField != null) ? weightField.NumericValue.LongValue : 0);
            IIndexableField payloadField = doc.GetField(PayloadFieldName);
            if (payloadField == null)
                AssertTrue(inputIterator.Payload().Length == 0);
            else
                AssertEquals(inputIterator.Payload(), payloadField.BinaryValue);
            HashSet<BytesRef> oriCtxs = new HashSet<BytesRef>();
            HashSet<BytesRef> contextSet = inputIterator.Contexts();
            foreach (IIndexableField ctxf in doc.GetFields(ContextFieldName))
            {
                oriCtxs.Add(ctxf.BinaryValue);
            }

            AssertEquals(oriCtxs.Count, contextSet.Count);
        }

        foreach (string invalidTerm in invalidDocTerms)
        {
            AssertNotNull(docs.RemoveAt(invalidTerm));
        }

        AssertTrue(docs.IsEmpty());

        IOUtils.Dispose(ir, analyzer, dir);
    }

    public virtual void TestWithDeletions()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        KeyValuePair<IList<string>, Dictionary<string, Document>> res = GenerateIndexDocuments(AtLeast(200), false);
        Dictionary<string, Document> docs = res.Value;
        IList<string> invalidDocTerms = res.Key;
        Random rand = Random();
        IList<string> termsToDel = new List<string>();
        foreach (Document doc in docs.Values())
        {
            IIndexableField f2 = doc.GetField(FieldName);
            if (rand.NextBoolean() && f2 != null && !invalidDocTerms.Contains(f2.StringValue))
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
        AssertEquals(ir.NumDocs, docs.Count);
        IDictionary dictionary = new DocumentDictionary(ir, FieldName, WeightFieldName);
        IInputIterator inputIterator = dictionary.GetEntryIterator();
        BytesRef f;
        while ((f = inputIterator.Next()) != null)
        {
            Document doc = docs.RemoveAt(f.Utf8ToString());
            AssertTrue(f.Equals(new BytesRef(doc.Get(FieldName))));
            IIndexableField weightField = doc.GetField(WeightFieldName);
            AssertEquals(inputIterator.Weight(), (weightField != null) ? weightField.NumericValue.LongValue : 0);
            AssertNull(inputIterator.Payload());
        }

        foreach (string invalidTerm in invalidDocTerms)
        {
            AssertNotNull(docs.RemoveAt(invalidTerm));
        }

        AssertTrue(docs.IsEmpty());

        IOUtils.Dispose(ir, analyzer, dir);
    }

    public virtual void TestMultiValuedField()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(Random(), analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);

        IList<Suggestion> suggestions = IndexMultiValuedDocuments(AtLeast(1000), writer);
        writer.Commit();
        writer.Dispose();

        IndexReader ir = DirectoryReader.Open(dir);
        IDictionary dictionary = new DocumentDictionary(ir, FieldName, WeightFieldName, PayloadFieldName, ContextFieldName);
        IInputIterator inputIterator = dictionary.GetEntryIterator();
        BytesRef f;
        IEnumerator<Suggestion> suggestionsIter = suggestions.GetEnumerator();
        while ((f = inputIterator.Next()) != null)
        {
            AssertTrue(suggestionsIter.MoveNext());
            Suggestion nextSuggestion = suggestionsIter.Current;
            AssertTrue(f.Equals(nextSuggestion.term));
            long weight = nextSuggestion.weight;
            AssertEquals(inputIterator.Weight(), (weight != -1) ? weight : 0);
            AssertEquals(inputIterator.Payload(), nextSuggestion.payload);
            AssertTrue(Objects.Equals(inputIterator.Contexts(), nextSuggestion.contexts));
        }

        AssertFalse(suggestionsIter.MoveNext());
        IOUtils.Dispose(ir, analyzer, dir);
    }

    /// <summary>
    /// Returns Pair(list of invalid document terms, Map of document term -&gt; document)
    /// </summary>
    private KeyValuePair<IList<string>, Dictionary<string, Document>> GenerateIndexDocuments(int ndocs, bool requiresContexts)
    {
        Dictionary<string, Document> docs = new Dictionary<string, Document>();
        IList<string> invalidDocTerms = new List<string>();
        for (int i = 0; i < ndocs; i++)
        {
            Document doc = new Document();
            bool invalidDoc = false;
            Field field = null;
            // usually have valid term field in document
            if (Usually())
            {
                field = new TextField(FieldName, "field_" + i, Field.Store.Yes);
                doc.Add(field);
            }
            else
            {
                invalidDoc = true;
            }

            // even if payload is not required usually have it
            if (Usually())
            {
                Field payload = new StoredField(PayloadFieldName, new BytesRef("payload_" + i));
                doc.Add(payload);
            }

            if (requiresContexts || Usually())
            {
                if (Usually())
                {
                    for (int j = 0; j < AtLeast(2); j++)
                    {
                        doc.Add(new StoredField(ContextFieldName, new BytesRef("context_" + i + "_" + j)));
                    }
                }
                // we should allow entries without context
            }

            // usually have valid weight field in document
            if (Usually())
            {
                Field weight = new StoredField(WeightFieldName, 100D + i);
                doc.Add(weight);
                weight = new NumericDocValuesField(WeightFieldName, 100 + i);
                doc.Add(weight);
            }

            string term;
            if (invalidDoc)
            {
                term = (field != null) ? field.StringValue : "invalid_" + i;
                invalidDocTerms.Add(term);
            }
            else
            {
                term = field.StringValue;
            }

            docs.Put(term, doc);
        }

        return KeyValuePair.Create(invalidDocTerms, docs);
    }

    private IList<Suggestion> IndexMultiValuedDocuments(int numDocs, RandomIndexWriter writer)
    {
        IList<Suggestion> suggestionList = new List<Suggestion>(numDocs);

        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            Field field;
            BytesRef payloadValue;
            HashSet<BytesRef> contextValues = new HashSet<BytesRef>();
            long numericValue = -1; // -1 for missing weight
            BytesRef term;

            payloadValue = new BytesRef("payload_" + i);
            field = new StoredField(PayloadFieldName, payloadValue);
            doc.Add(field);

            if (Usually())
            {
                numericValue = 100 + i;
                field = new NumericDocValuesField(WeightFieldName, numericValue);
                doc.Add(field);
            }

            int numContexts = AtLeast(1);
            for (int j = 0; j < numContexts; j++)
            {
                BytesRef contextValue = new BytesRef("context_" + i + "_" + j);
                field = new StoredField(ContextFieldName, contextValue);
                doc.Add(field);
                contextValues.Add(contextValue);
            }

            int numSuggestions = AtLeast(2);
            for (int j = 0; j < numSuggestions; j++)
            {
                term = new BytesRef("field_" + i + "_" + j);
                field = new StoredField(FieldName, term);
                doc.Add(field);

                Suggestion suggestionValue = new Suggestion();
                suggestionValue.payload = payloadValue;
                suggestionValue.contexts = contextValues;
                suggestionValue.weight = numericValue;
                suggestionValue.term = term;
                suggestionList.Add(suggestionValue);
            }

            writer.AddDocument(doc);
        }

        return suggestionList;
    }

    private class Suggestion
    {
        internal long weight;
        internal BytesRef payload;
        internal HashSet<BytesRef> contexts;
        internal BytesRef term;
    }
}
