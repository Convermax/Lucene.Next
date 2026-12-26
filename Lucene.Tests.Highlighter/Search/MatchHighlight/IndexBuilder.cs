using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Util;

namespace Lucene.Search.MatchHighlight;

/// <summary>
/// Utility class for building an ephemeral document index and running a block of code on its reader.
/// </summary>
internal class IndexBuilder
{
    public static readonly string FldId = "id";
    public static readonly string FldSortOrder = "id_order";

    private readonly Func<string, string, IIndexableField> toField;
    private readonly List<Document> documents = new List<Document>();
    private int seq;

    internal class DocFields
    {
        internal readonly Document document;
        private readonly Func<string, string, IIndexableField> toField;

        public DocFields(Document doc, Func<string, string, IIndexableField> toField)
        {
            this.document = doc;
            this.toField = toField;
        }

        public virtual void Add(string field, params string[] values)
        {
            if (Asserts.Enabled && !(values.Length > 0))
                throw new InvalidOperationException("At least one field value is required.");
            foreach (string value in values)
            {
                document.Add(toField(field, value));
            }
        }
    }

    internal IndexBuilder(Func<string, string, IIndexableField> valueToField)
    {
        this.toField = valueToField;
    }

    public virtual IndexBuilder Doc(string field, params string[] values)
    {
        return Doc(fields =>
        {
            fields.Add(field, values);
        });
    }

    public virtual IndexBuilder Doc(Action<DocFields> fields)
    {
        Document doc = new Document();
        doc.Add(new NumericDocValuesField(FldSortOrder, seq));
        doc.Add(new StringField(FldId, JavaText.Format(seq++), Field.Store.Yes));
        fields(new DocFields(doc, toField));
        documents.Add(doc);
        return this;
    }

    public virtual IndexBuilder Build(Analyzer analyzer, LuceneTestCase.ThrowingConsumer<DirectoryReader> block)
    {
        IndexWriterConfig config = new IndexWriterConfig(analyzer);
        config.IndexSort = new Sort(new SortField(FldSortOrder, SortFieldType.Long));
        using (Directory directory = new ByteBuffersDirectory())
        {
            IndexWriter iw = new IndexWriter(directory, config);
            foreach (Document doc in documents)
            {
                iw.AddDocument(doc);
            }

            if (LuceneTestCase.RandomBoolean())
            {
                iw.Commit();
            }

            iw.Flush();

            using (DirectoryReader reader = DirectoryReader.Open(iw))
            {
                block(reader);
            }
        }

        return this;
    }
}
