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
    private static readonly IIndexWriterAccess INDEX_WRITER_ACCESS = TestSecrets.GetIndexWriterAccess();
    public static readonly FieldType customType = new FieldType(TextField.TYPE_STORED);
    public static readonly string FIELD_1_TEXT = "field one text";
    public static readonly string TEXT_FIELD_1_KEY = "textField1";
    public static readonly Field textField1;
    static DocHelper()
    {
        textField1 = new Field(TEXT_FIELD_1_KEY, FIELD_1_TEXT, customType);
        TEXT_TYPE_STORED_WITH_TVS = new FieldType(TextField.TYPE_STORED);
        TEXT_TYPE_STORED_WITH_TVS.SetStoreTermVectors(true);
        TEXT_TYPE_STORED_WITH_TVS.SetStoreTermVectorPositions(true);
        TEXT_TYPE_STORED_WITH_TVS.SetStoreTermVectorOffsets(true);
        TEXT_TYPE_STORED_WITH_TVS.Freeze();
        textField2 = new Field(TEXT_FIELD_2_KEY, FIELD_2_TEXT, TEXT_TYPE_STORED_WITH_TVS);
        customType3 = new FieldType(TextField.TYPE_STORED);
        customType3.SetOmitNorms(true);
        textField3 = new Field(TEXT_FIELD_3_KEY, FIELD_3_TEXT, customType3);
        keyField = new StringField(KEYWORD_FIELD_KEY, KEYWORD_TEXT, Field.Store.YES);
        customType5 = new FieldType(TextField.TYPE_STORED);
        customType5.SetOmitNorms(true);
        customType5.SetTokenized(false);
        noNormsField = new Field(NO_NORMS_KEY, NO_NORMS_TEXT, customType5);
        customType6 = new FieldType(TextField.TYPE_STORED);
        customType6.SetIndexOptions(IndexOptions.DOCS);
        noTFField = new Field(NO_TF_KEY, NO_TF_TEXT, customType6); customType7 = new FieldType();
        customType7.SetStored(true);
        unIndField = new Field(UNINDEXED_FIELD_KEY, UNINDEXED_FIELD_TEXT, customType7);
        STRING_TYPE_STORED_WITH_TVS = new FieldType(StringField.TYPE_STORED);
        STRING_TYPE_STORED_WITH_TVS.SetStoreTermVectors(true);
        STRING_TYPE_STORED_WITH_TVS.SetStoreTermVectorPositions(true);
        STRING_TYPE_STORED_WITH_TVS.SetStoreTermVectorOffsets(true);
        STRING_TYPE_STORED_WITH_TVS.Freeze();
        customType8 = new FieldType(TextField.TYPE_NOT_STORED);
        customType8.SetStoreTermVectors(true);
        textUtfField2 = new Field(TEXT_FIELD_UTF2_KEY, FIELD_UTF2_TEXT, TEXT_TYPE_STORED_WITH_TVS);
        unStoredField2 = new Field(UNSTORED_FIELD_2_KEY, UNSTORED_2_FIELD_TEXT, customType8);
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

        LAZY_FIELD_BINARY_BYTES = "These are some binary field bytes".GetBytes(Encoding.UTF8);
        lazyFieldBinary = new StoredField(LAZY_FIELD_BINARY_KEY, LAZY_FIELD_BINARY_BYTES);
        fields[fields.Length - 2] = lazyFieldBinary;
        LARGE_LAZY_FIELD_TEXT = buffer.ToString();
        largeLazyField = new Field(LARGE_LAZY_FIELD_KEY, LARGE_LAZY_FIELD_TEXT, customType);
        fields[fields.Length - 1] = largeLazyField;
        for (int i = 0; i < fields.Length; i++)
        {
            IIndexableField f = fields[i];
            Add(all, f);
            if (f.FieldType().IndexOptions != IndexOptions.NONE)
                Add(indexed, f);
            else
                Add(unindexed, f);
            if (f.FieldType().StoreTermVectors)
                Add(termvector, f);
            if (f.FieldType().IndexOptions != IndexOptions.NONE && !f.FieldType().StoreTermVectors)
                Add(notermvector, f);
            if (f.FieldType().IsStored)
                Add(stored, f);
            else
                Add(unstored, f);
            if (f.FieldType().IndexOptions == IndexOptions.DOCS)
                Add(noTf, f);
            if (f.FieldType().OmitNorms)
                Add(noNorms, f);
            if (f.FieldType().IndexOptions == IndexOptions.DOCS)
                Add(noTf, f);
        }
        nameValues = new Dictionary<string, object>();
        nameValues.Put(TEXT_FIELD_1_KEY, FIELD_1_TEXT);
        nameValues.Put(TEXT_FIELD_2_KEY, FIELD_2_TEXT);
        nameValues.Put(TEXT_FIELD_3_KEY, FIELD_3_TEXT);
        nameValues.Put(KEYWORD_FIELD_KEY, KEYWORD_TEXT);
        nameValues.Put(NO_NORMS_KEY, NO_NORMS_TEXT);
        nameValues.Put(NO_TF_KEY, NO_TF_TEXT);
        nameValues.Put(UNINDEXED_FIELD_KEY, UNINDEXED_FIELD_TEXT);
        nameValues.Put(UNSTORED_FIELD_1_KEY, UNSTORED_1_FIELD_TEXT);
        nameValues.Put(UNSTORED_FIELD_2_KEY, UNSTORED_2_FIELD_TEXT);
        nameValues.Put(LAZY_FIELD_KEY, LAZY_FIELD_TEXT);
        nameValues.Put(LAZY_FIELD_BINARY_KEY, LAZY_FIELD_BINARY_BYTES);
        nameValues.Put(LARGE_LAZY_FIELD_KEY, LARGE_LAZY_FIELD_TEXT);
        nameValues.Put(TEXT_FIELD_UTF1_KEY, FIELD_UTF1_TEXT);
        nameValues.Put(TEXT_FIELD_UTF2_KEY, FIELD_UTF2_TEXT);
    }

    public static readonly FieldType TEXT_TYPE_STORED_WITH_TVS;
    public static readonly string FIELD_2_TEXT = "field field field two text";
    // Fields will be lexicographically sorted.  So, the order is: field, text, two
    public static readonly int[] FIELD_2_FREQS = new[]
    {
        3,
        1,
        1
    };
    public static readonly string TEXT_FIELD_2_KEY = "textField2";
    public static readonly Field textField2;

    public static readonly FieldType customType3;
    public static readonly string FIELD_3_TEXT = "aaaNoNorms aaaNoNorms bbbNoNorms";
    public static readonly string TEXT_FIELD_3_KEY = "textField3";
    public static readonly Field textField3;

    public static readonly string KEYWORD_TEXT = "Keyword";
    public static readonly string KEYWORD_FIELD_KEY = "keyField";
    public static readonly Field keyField;

    public static readonly FieldType customType5;
    public static readonly string NO_NORMS_TEXT = "omitNormsText";
    public static readonly string NO_NORMS_KEY = "omitNorms";
    public static readonly Field noNormsField;

    public static readonly FieldType customType6;
    public static readonly string NO_TF_TEXT = "analyzed with no tf and positions";
    public static readonly string NO_TF_KEY = "omitTermFreqAndPositions";
    public static readonly Field noTFField;

    public static readonly FieldType customType7;
    public static readonly string UNINDEXED_FIELD_TEXT = "unindexed field text";
    public static readonly string UNINDEXED_FIELD_KEY = "unIndField";
    public static readonly Field unIndField;

    public static readonly FieldType STRING_TYPE_STORED_WITH_TVS;

    public static readonly string UNSTORED_1_FIELD_TEXT = "unstored field text";
    public static readonly string UNSTORED_FIELD_1_KEY = "unStoredField1";
    public static readonly Field unStoredField1 = new TextField(UNSTORED_FIELD_1_KEY, UNSTORED_1_FIELD_TEXT, Field.Store.NO);
    public static readonly FieldType customType8;
    public static readonly string UNSTORED_2_FIELD_TEXT = "unstored field text";
    public static readonly string UNSTORED_FIELD_2_KEY = "unStoredField2";
    public static readonly Field unStoredField2;

    public static readonly string LAZY_FIELD_BINARY_KEY = "lazyFieldBinary";
    public static byte[] LAZY_FIELD_BINARY_BYTES;
    public static Field lazyFieldBinary;
    public static readonly string LAZY_FIELD_KEY = "lazyField";
    public static readonly string LAZY_FIELD_TEXT = "These are some field bytes";
    public static readonly Field lazyField = new Field(LAZY_FIELD_KEY, LAZY_FIELD_TEXT, customType);
    public static readonly string LARGE_LAZY_FIELD_KEY = "largeLazyField";
    public static string LARGE_LAZY_FIELD_TEXT;
    public static Field largeLazyField;
    // From Issue 509
    public static readonly string FIELD_UTF1_TEXT = "field one 一text";
    public static readonly string TEXT_FIELD_UTF1_KEY = "textField1Utf8";
    public static readonly Field textUtfField1 = new Field(TEXT_FIELD_UTF1_KEY, FIELD_UTF1_TEXT, customType);
    public static readonly string FIELD_UTF2_TEXT = "field field field 一two text";
    // Fields will be lexicographically sorted.  So, the order is: field, text, two
    public static readonly int[] FIELD_UTF2_FREQS = new[]
    {
        3,
        1,
        1
    };
    public static readonly string TEXT_FIELD_UTF2_KEY = "textField2Utf8";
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
        return WriteDoc(dir, new MockAnalyzer(random, MockTokenizer.WHITESPACE, false), null, doc);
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
        SegmentCommitInfo info = INDEX_WRITER_ACCESS.NewestSegment(writer);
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
        doc.Add(new Field("id", Convert.ToString(n), STRING_TYPE_STORED_WITH_TVS));
        doc.Add(new Field("indexname", indexName, STRING_TYPE_STORED_WITH_TVS));
        sb.Append("a");
        sb.Append(n);
        doc.Add(new Field("field1", sb.ToString(), TEXT_TYPE_STORED_WITH_TVS));
        sb.Append(" b");
        sb.Append(n);
        for (int i = 1; i < numFields; i++)
        {
            doc.Add(new Field("field" + (i + 1), sb.ToString(), TEXT_TYPE_STORED_WITH_TVS));
        }

        return doc;
    }
}
