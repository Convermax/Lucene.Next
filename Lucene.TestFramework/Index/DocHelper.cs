using System.Text;
using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Internal.Tests;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;

namespace Lucene.Tests.Index;

public class DocHelper
{
    private static readonly IIndexWriterAccess IndexWriterAccess = TestSecrets.GetIndexWriterAccess();
    public static readonly FieldType customType = new FieldType(TextField.TypeStored);
    public static readonly string Field1Text = "field one text";
    public static readonly string TextField1Key = "textField1";
    public static readonly Field textField1;
    static DocHelper()
    {
        textField1 = new Field(TextField1Key, Field1Text, customType);
        TextTypeStoredWithTvs = new FieldType(TextField.TypeStored);
        TextTypeStoredWithTvs.SetStoreTermVectors(true);
        TextTypeStoredWithTvs.SetStoreTermVectorPositions(true);
        TextTypeStoredWithTvs.SetStoreTermVectorOffsets(true);
        TextTypeStoredWithTvs.Freeze();
        textField2 = new Field(TextField2Key, Field2Text, TextTypeStoredWithTvs);
        customType3 = new FieldType(TextField.TypeStored);
        customType3.SetOmitNorms(true);
        textField3 = new Field(TextField3Key, Field3Text, customType3);
        keyField = new StringField(KeywordFieldKey, KeywordText, Field.Store.Yes);
        customType5 = new FieldType(TextField.TypeStored);
        customType5.SetOmitNorms(true);
        customType5.SetTokenized(false);
        noNormsField = new Field(NoNormsKey, NoNormsText, customType5);
        customType6 = new FieldType(TextField.TypeStored);
        customType6.SetIndexOptions(IndexOptions.Docs);
        noTFField = new Field(NoTfKey, NoTfText, customType6); customType7 = new FieldType();
        customType7.SetStored(true);
        unIndField = new Field(UnindexedFieldKey, UnindexedFieldText, customType7);
        StringTypeStoredWithTvs = new FieldType(StringField.TypeStored);
        StringTypeStoredWithTvs.SetStoreTermVectors(true);
        StringTypeStoredWithTvs.SetStoreTermVectorPositions(true);
        StringTypeStoredWithTvs.SetStoreTermVectorOffsets(true);
        StringTypeStoredWithTvs.Freeze();
        customType8 = new FieldType(TextField.TypeNotStored);
        customType8.SetStoreTermVectors(true);
        textUtfField2 = new Field(TextFieldUtf2Key, FieldUtf2Text, TextTypeStoredWithTvs);
        unStoredField2 = new Field(UnstoredField2Key, Unstored2FieldText, customType8);
        fields = new Field[]
        {
            textField1,
            textField2,
            textField3,
            keyField,
            noNormsField,
            noTFField,
            unIndField,
            unStoredField1,
            unStoredField2,
            textUtfField1,
            textUtfField2,
            lazyField,
            lazyFieldBinary,
            largeLazyField
        };
        // Initialize the large Lazy Field
        StringBuilder buffer = new StringBuilder();
        for (int i = 0; i < 10000; i++)
        {
            buffer.Append("Lazily loading lengths of language in lieu of laughing ");
        }

        LazyFieldBinaryBytes = "These are some binary field bytes".GetBytes(Encoding.UTF8);
        lazyFieldBinary = new StoredField(LazyFieldBinaryKey, LazyFieldBinaryBytes);
        fields[fields.Length - 2] = lazyFieldBinary;
        LargeLazyFieldText = buffer.ToString();
        largeLazyField = new Field(LargeLazyFieldKey, LargeLazyFieldText, customType);
        fields[fields.Length - 1] = largeLazyField;
        for (int i = 0; i < fields.Length; i++)
        {
            IIndexableField f = fields[i];
            Add(all, f);
            if (f.FieldType().IndexOptions != IndexOptions.None)
                Add(indexed, f);
            else
                Add(unindexed, f);
            if (f.FieldType().StoreTermVectors)
                Add(termvector, f);
            if (f.FieldType().IndexOptions != IndexOptions.None && !f.FieldType().StoreTermVectors)
                Add(notermvector, f);
            if (f.FieldType().IsStored)
                Add(stored, f);
            else
                Add(unstored, f);
            if (f.FieldType().IndexOptions == IndexOptions.Docs)
                Add(noTf, f);
            if (f.FieldType().OmitNorms)
                Add(noNorms, f);
            if (f.FieldType().IndexOptions == IndexOptions.Docs)
                Add(noTf, f);
        }
        nameValues = new Dictionary<string, object>();
        nameValues.Put(TextField1Key, Field1Text);
        nameValues.Put(TextField2Key, Field2Text);
        nameValues.Put(TextField3Key, Field3Text);
        nameValues.Put(KeywordFieldKey, KeywordText);
        nameValues.Put(NoNormsKey, NoNormsText);
        nameValues.Put(NoTfKey, NoTfText);
        nameValues.Put(UnindexedFieldKey, UnindexedFieldText);
        nameValues.Put(UnstoredField1Key, Unstored1FieldText);
        nameValues.Put(UnstoredField2Key, Unstored2FieldText);
        nameValues.Put(LazyFieldKey, LazyFieldText);
        nameValues.Put(LazyFieldBinaryKey, LazyFieldBinaryBytes);
        nameValues.Put(LargeLazyFieldKey, LargeLazyFieldText);
        nameValues.Put(TextFieldUtf1Key, FieldUtf1Text);
        nameValues.Put(TextFieldUtf2Key, FieldUtf2Text);
    }

    public static readonly FieldType TextTypeStoredWithTvs;
    public static readonly string Field2Text = "field field field two text";
    // Fields will be lexicographically sorted.  So, the order is: field, text, two
    public static readonly int[] Field2Freqs = new[]
    {
        3,
        1,
        1
    };
    public static readonly string TextField2Key = "textField2";
    public static readonly Field textField2;

    public static readonly FieldType customType3;
    public static readonly string Field3Text = "aaaNoNorms aaaNoNorms bbbNoNorms";
    public static readonly string TextField3Key = "textField3";
    public static readonly Field textField3;

    public static readonly string KeywordText = "Keyword";
    public static readonly string KeywordFieldKey = "keyField";
    public static readonly Field keyField;

    public static readonly FieldType customType5;
    public static readonly string NoNormsText = "omitNormsText";
    public static readonly string NoNormsKey = "omitNorms";
    public static readonly Field noNormsField;

    public static readonly FieldType customType6;
    public static readonly string NoTfText = "analyzed with no tf and positions";
    public static readonly string NoTfKey = "omitTermFreqAndPositions";
    public static readonly Field noTFField;

    public static readonly FieldType customType7;
    public static readonly string UnindexedFieldText = "unindexed field text";
    public static readonly string UnindexedFieldKey = "unIndField";
    public static readonly Field unIndField;

    public static readonly FieldType StringTypeStoredWithTvs;

    public static readonly string Unstored1FieldText = "unstored field text";
    public static readonly string UnstoredField1Key = "unStoredField1";
    public static readonly Field unStoredField1 = new TextField(UnstoredField1Key, Unstored1FieldText, Field.Store.No);
    public static readonly FieldType customType8;
    public static readonly string Unstored2FieldText = "unstored field text";
    public static readonly string UnstoredField2Key = "unStoredField2";
    public static readonly Field unStoredField2;

    public static readonly string LazyFieldBinaryKey = "lazyFieldBinary";
    public static byte[] LazyFieldBinaryBytes;
    public static Field lazyFieldBinary;
    public static readonly string LazyFieldKey = "lazyField";
    public static readonly string LazyFieldText = "These are some field bytes";
    public static readonly Field lazyField = new Field(LazyFieldKey, LazyFieldText, customType);
    public static readonly string LargeLazyFieldKey = "largeLazyField";
    public static string LargeLazyFieldText;
    public static Field largeLazyField;
    // From Issue 509
    public static readonly string FieldUtf1Text = "field one 一text";
    public static readonly string TextFieldUtf1Key = "textField1Utf8";
    public static readonly Field textUtfField1 = new Field(TextFieldUtf1Key, FieldUtf1Text, customType);
    public static readonly string FieldUtf2Text = "field field field 一two text";
    // Fields will be lexicographically sorted.  So, the order is: field, text, two
    public static readonly int[] FieldUtf2Freqs = new[]
    {
        3,
        1,
        1
    };
    public static readonly string TextFieldUtf2Key = "textField2Utf8";
    public static readonly Field textUtfField2;
    public static readonly Dictionary<string, object> nameValues;
    // ordered list of all the fields...
    // could use LinkedHashMap for this purpose if Java1.4 is OK
    public static readonly Field[] fields;
    public static readonly Dictionary<string, IIndexableField> all = new Dictionary<string, IIndexableField>();
    public static readonly Dictionary<string, IIndexableField> indexed = new Dictionary<string, IIndexableField>();
    public static readonly Dictionary<string, IIndexableField> stored = new Dictionary<string, IIndexableField>();
    public static readonly Dictionary<string, IIndexableField> unstored = new Dictionary<string, IIndexableField>();
    public static readonly Dictionary<string, IIndexableField> unindexed = new Dictionary<string, IIndexableField>();
    public static readonly Dictionary<string, IIndexableField> termvector = new Dictionary<string, IIndexableField>();
    public static readonly Dictionary<string, IIndexableField> notermvector = new Dictionary<string, IIndexableField>();
    public static readonly Dictionary<string, IIndexableField> lazy = new Dictionary<string, IIndexableField>();
    public static readonly Dictionary<string, IIndexableField> noNorms = new Dictionary<string, IIndexableField>();
    public static readonly Dictionary<string, IIndexableField> noTf = new Dictionary<string, IIndexableField>();

    private static void Add(Dictionary<string, IIndexableField> map, IIndexableField field)
    {
        map.Put(field.Name(), field);
    }

    /// <summary>
    /// Adds the fields above to a document
    /// </summary>
    /// <param name = "doc">The document to write</param>
    public static void SetupDoc(Document doc)
    {
        foreach (Field field in fields)
        {
            doc.Add(field);
        }
    }

    /// <summary>
    /// Writes the document to the directory using a segment named "test"; returns the SegmentInfo
    /// describing the new segment
    /// </summary>
    public static SegmentCommitInfo WriteDoc(Random random, Directory dir, Document doc)
    {
        return WriteDoc(dir, new MockAnalyzer(random, MockTokenizer.Whitespace, false), null, doc);
    }

    /// <summary>
    /// Writes the document to the directory using the analyzer and the similarity score; returns the
    /// SegmentInfo describing the new segment
    /// </summary>
    public static SegmentCommitInfo WriteDoc(Directory dir, Analyzer analyzer, Similarity similarity, Document doc)
    {
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(analyzer).SetSimilarity(similarity == null ? IndexSearcher.GetDefaultSimilarity() : similarity));
        // writer.setNoCFSRatio(0.0);
        writer.AddDocument(doc);
        writer.Commit();
        SegmentCommitInfo info = IndexWriterAccess.NewestSegment(writer);
        writer.Dispose();
        return info;
    }

    public static int NumFields(Document doc)
    {
        return doc.GetFields().Count;
    }

    public static Document CreateDocument(int n, string indexName, int numFields)
    {
        StringBuilder sb = new StringBuilder();
        Document doc = new Document();
        doc.Add(new Field("id", Convert.ToString(n), StringTypeStoredWithTvs));
        doc.Add(new Field("indexname", indexName, StringTypeStoredWithTvs));
        sb.Append("a");
        sb.Append(n);
        doc.Add(new Field("field1", sb.ToString(), TextTypeStoredWithTvs));
        sb.Append(" b");
        sb.Append(n);
        for (int i = 1; i < numFields; i++)
        {
            doc.Add(new Field("field" + (i + 1), sb.ToString(), TextTypeStoredWithTvs));
        }

        return doc;
    }
}
