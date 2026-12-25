using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestDateSort : LuceneTestCase
{
    private static readonly string TextFieldName = "text";
    private static readonly string DateTimeField = "dateTime";
    private Directory directory;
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

    public override void Dispose()
    {
        reader.Dispose();
        directory.Dispose();
        base.Dispose();
    }

    public virtual void TestReverseDateSort()
    {
        IndexSearcher searcher = NewSearcher(reader);
        Sort sort = new Sort(new SortField(DateTimeField, SortFieldType.String, true));
        Query query = new TermQuery(new Term(TextFieldName, "document"));
        // Execute the search and process the search results.
        string[] actualOrder = new string[5];
        ScoreDoc[] hits = searcher.Search(query, 1000, sort).ScoreDocs;
        StoredFields storedFields = searcher.GetStoredFields();
        for (int i = 0; i < hits.Length; i++)
        {
            Document document = storedFields.GetDocument(hits[i].Doc);
            string text = document[TextFieldName];
            actualOrder[i] = text;
        }

        // Set up the expected order (i.e. Document 5, 4, 3, 2, 1).
        string[] expectedOrder = new string[5];
        expectedOrder[0] = "Document 5";
        expectedOrder[1] = "Document 4";
        expectedOrder[2] = "Document 3";
        expectedOrder[3] = "Document 2";
        expectedOrder[4] = "Document 1";
        AssertEquals(Arrays.AsList(expectedOrder), Arrays.AsList(actualOrder));
    }

    private Document CreateDocument(string text, long time)
    {
        Document document = new Document();
        // Add the text field.
        Field textField = NewTextField(TextFieldName, text, Field.Store.Yes);
        document.Add(textField);
        // Add the date/time field.
        string dateTimeString = DateTools.TimeToString(time, DateTools.Resolution.Second);
        Field dateTimeField = NewStringField(DateTimeField, dateTimeString, Field.Store.Yes);
        document.Add(dateTimeField);
        document.Add(new SortedDocValuesField(DateTimeField, NewBytesRef(dateTimeString)));
        return document;
    }
}
