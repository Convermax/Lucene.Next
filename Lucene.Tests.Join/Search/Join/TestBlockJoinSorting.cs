using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Join;

public class TestBlockJoinSorting : LuceneTestCase
{
    public virtual void TestNestedSorting()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);

        IList<Document> docs = new List<Document>();
        Document document = new Document();
        document.Add(new StringField("field2", "a", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("a")));
        document.Add(new StringField("filter_1", "T", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("field2", "b", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("b")));
        document.Add(new StringField("filter_1", "T", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("field2", "c", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("c")));
        document.Add(new StringField("filter_1", "T", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("__type", "parent", Field.Store.No));
        document.Add(new StringField("field1", "a", Field.Store.No));
        docs.Add(document);
        w.AddDocuments(docs);
        w.Commit();

        docs.Clear();
        document = new Document();
        document.Add(new StringField("field2", "c", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("c")));
        document.Add(new StringField("filter_1", "T", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("field2", "d", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("d")));
        document.Add(new StringField("filter_1", "T", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("field2", "e", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("e")));
        document.Add(new StringField("filter_1", "T", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("__type", "parent", Field.Store.No));
        document.Add(new StringField("field1", "b", Field.Store.No));
        docs.Add(document);
        w.AddDocuments(docs);

        docs.Clear();
        document = new Document();
        document.Add(new StringField("field2", "e", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("e")));
        document.Add(new StringField("filter_1", "T", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("field2", "f", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("f")));
        document.Add(new StringField("filter_1", "T", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("field2", "g", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("g")));
        document.Add(new StringField("filter_1", "T", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("__type", "parent", Field.Store.No));
        document.Add(new StringField("field1", "c", Field.Store.No));
        docs.Add(document);
        w.AddDocuments(docs);

        docs.Clear();
        document = new Document();
        document.Add(new StringField("field2", "g", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("g")));
        document.Add(new StringField("filter_1", "T", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("field2", "h", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("h")));
        document.Add(new StringField("filter_1", "F", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("field2", "i", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("i")));
        document.Add(new StringField("filter_1", "F", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("__type", "parent", Field.Store.No));
        document.Add(new StringField("field1", "d", Field.Store.No));
        docs.Add(document);
        w.AddDocuments(docs);
        w.Commit();

        docs.Clear();
        document = new Document();
        document.Add(new StringField("field2", "i", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("i")));
        document.Add(new StringField("filter_1", "F", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("field2", "j", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("j")));
        document.Add(new StringField("filter_1", "F", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("field2", "k", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("k")));
        document.Add(new StringField("filter_1", "F", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("__type", "parent", Field.Store.No));
        document.Add(new StringField("field1", "f", Field.Store.No));
        docs.Add(document);
        w.AddDocuments(docs);

        docs.Clear();
        document = new Document();
        document.Add(new StringField("field2", "k", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("k")));
        document.Add(new StringField("filter_1", "T", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("field2", "l", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("l")));
        document.Add(new StringField("filter_1", "T", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("field2", "m", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("m")));
        document.Add(new StringField("filter_1", "T", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("__type", "parent", Field.Store.No));
        document.Add(new StringField("field1", "g", Field.Store.No));
        docs.Add(document);
        w.AddDocuments(docs);

        docs.Clear();
        document = new Document();
        document.Add(new StringField("field2", "m", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("m")));
        document.Add(new StringField("filter_1", "T", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("field2", "n", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("n")));
        document.Add(new StringField("filter_1", "F", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("field2", "o", Field.Store.No));
        document.Add(new SortedDocValuesField("field2", new BytesRef("o")));
        document.Add(new StringField("filter_1", "F", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("__type", "parent", Field.Store.No));
        document.Add(new StringField("field1", "i", Field.Store.No));
        docs.Add(document);
        w.AddDocuments(docs);
        w.Commit();

        IndexSearcher searcher = new IndexSearcher(DirectoryReader.Open(w.w));
        w.Dispose();
        IBitSetProducer parentFilter = new QueryBitSetProducer(new TermQuery(new Term("__type", "parent")));
        CheckJoinIndex.Check(searcher.IndexReader, parentFilter);
        IBitSetProducer childFilter = new QueryBitSetProducer(new PrefixQuery(new Term("field2")));
        ToParentBlockJoinQuery query = new ToParentBlockJoinQuery(new PrefixQuery(new Term("field2")), parentFilter, ScoreMode.None);

        // Sort by field ascending, order first
        ToParentBlockJoinSortField sortField = new ToParentBlockJoinSortField("field2", SortFieldType.String, false, parentFilter, childFilter);
        Sort sort = new Sort(sortField);
        TopFieldDocs topDocs = searcher.Search(query, 5, sort);
        AssertEquals(7, topDocs.TotalHits.Value);
        AssertEquals(5, topDocs.ScoreDocs.Length);
        AssertEquals(3, topDocs.ScoreDocs[0].Doc);
        AssertEquals("a", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(7, topDocs.ScoreDocs[1].Doc);
        AssertEquals("c", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(11, topDocs.ScoreDocs[2].Doc);
        AssertEquals("e", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[2]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(15, topDocs.ScoreDocs[3].Doc);
        AssertEquals("g", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[3]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(19, topDocs.ScoreDocs[4].Doc);
        AssertEquals("i", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[4]).Fields.GetValue(0)).Utf8ToString());

        // Sort by field ascending, order last
        sortField = NotEqual(sortField, () => new ToParentBlockJoinSortField("field2", SortFieldType.String, false, true, parentFilter, childFilter));

        sort = new Sort(sortField);
        topDocs = searcher.Search(query, 5, sort);
        AssertEquals(7, topDocs.TotalHits.Value);
        AssertEquals(5, topDocs.ScoreDocs.Length);
        AssertEquals(3, topDocs.ScoreDocs[0].Doc);
        AssertEquals("c", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(7, topDocs.ScoreDocs[1].Doc);
        AssertEquals("e", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(11, topDocs.ScoreDocs[2].Doc);
        AssertEquals("g", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[2]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(15, topDocs.ScoreDocs[3].Doc);
        AssertEquals("i", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[3]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(19, topDocs.ScoreDocs[4].Doc);
        AssertEquals("k", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[4]).Fields.GetValue(0)).Utf8ToString());

        // Sort by field descending, order last
        sortField = NotEqual(sortField, () => new ToParentBlockJoinSortField("field2", SortFieldType.String, true, parentFilter, childFilter));
        sort = new Sort(sortField);
        topDocs = searcher.Search(query, 5, sort);
        AssertEquals(topDocs.TotalHits.Value, 7);
        AssertEquals(5, topDocs.ScoreDocs.Length);
        AssertEquals(27, topDocs.ScoreDocs[0].Doc);
        AssertEquals("o", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(23, topDocs.ScoreDocs[1].Doc);
        AssertEquals("m", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(19, topDocs.ScoreDocs[2].Doc);
        AssertEquals("k", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[2]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(15, topDocs.ScoreDocs[3].Doc);
        AssertEquals("i", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[3]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(11, topDocs.ScoreDocs[4].Doc);
        AssertEquals("g", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[4]).Fields.GetValue(0)).Utf8ToString());

        // Sort by field descending, order last, sort filter (filter_1:T)
        IBitSetProducer childFilter1T = new QueryBitSetProducer(new TermQuery((new Term("filter_1", "T"))));
        query = new ToParentBlockJoinQuery(new TermQuery((new Term("filter_1", "T"))), parentFilter, ScoreMode.None);

        sortField = NotEqual(sortField, () => new ToParentBlockJoinSortField("field2", SortFieldType.String, true, parentFilter, childFilter1T));

        sort = new Sort(sortField);
        topDocs = searcher.Search(query, 5, sort);
        AssertEquals(6, topDocs.TotalHits.Value);
        AssertEquals(5, topDocs.ScoreDocs.Length);
        AssertEquals(23, topDocs.ScoreDocs[0].Doc);
        AssertEquals("m", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(27, topDocs.ScoreDocs[1].Doc);
        AssertEquals("m", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(11, topDocs.ScoreDocs[2].Doc);
        AssertEquals("g", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[2]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(15, topDocs.ScoreDocs[3].Doc);
        AssertEquals("g", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[3]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(7, topDocs.ScoreDocs[4].Doc);
        AssertEquals("e", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[4]).Fields.GetValue(0)).Utf8ToString());

        sortField = NotEqual(sortField, () => new ToParentBlockJoinSortField("field2", SortFieldType.String, true, new QueryBitSetProducer(new TermQuery(new Term("__type", "another"))), childFilter1T));

        searcher.IndexReader.Dispose();
        dir.Dispose();
    }

    public virtual void TestParentMissingValueNestedSorting()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);

        // Parent A (doc 2): children with values
        IList<Document> docs = new List<Document>();
        Document document = new Document();
        document.Add(new StringField("child", "true", Field.Store.No));
        document.Add(new NumericDocValuesField("sort_val", 20));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("child", "true", Field.Store.No));
        document.Add(new NumericDocValuesField("sort_val", 40));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("__type", "parent", Field.Store.No));
        docs.Add(document);
        w.AddDocuments(docs);
        w.Commit();

        // Parent B (doc 5): children with values
        docs.Clear();
        document = new Document();
        document.Add(new StringField("child", "true", Field.Store.No));
        document.Add(new NumericDocValuesField("sort_val", 10));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("child", "true", Field.Store.No));
        document.Add(new NumericDocValuesField("sort_val", 30));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("__type", "parent", Field.Store.No));
        docs.Add(document);
        w.AddDocuments(docs);

        // Parent C (doc 8): children without values
        docs.Clear();
        document = new Document();
        document.Add(new StringField("child", "true", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("child", "true", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("__type", "parent", Field.Store.No));
        docs.Add(document);
        w.AddDocuments(docs);
        w.Commit();

        IndexSearcher searcher = new IndexSearcher(DirectoryReader.Open(w.w));
        w.Dispose();
        IBitSetProducer parentFilter = new QueryBitSetProducer(new TermQuery(new Term("__type", "parent")));
        CheckJoinIndex.Check(searcher.IndexReader, parentFilter);
        IBitSetProducer childFilter = new QueryBitSetProducer(new TermQuery(new Term("child", "true")));
        ToParentBlockJoinQuery query = new ToParentBlockJoinQuery(new TermQuery(new Term("child", "true")), parentFilter, ScoreMode.None);

        // Sort by ascending, with smaller missing value
        ToParentBlockJoinSortField sortField = new ToParentBlockJoinSortField("sort_val", SortFieldType.Int, false, 5, null, parentFilter, childFilter);
        TopFieldDocs topDocs = searcher.Search(query, 10, new Sort(sortField));
        AssertEquals(3, topDocs.TotalHits.Value);
        AssertEquals(3, topDocs.ScoreDocs.Length);
        AssertEquals(8, topDocs.ScoreDocs[0].Doc);
        AssertEquals(5, (int)((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0));
        AssertEquals(5, topDocs.ScoreDocs[1].Doc);
        AssertEquals(10, (int)((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0));
        AssertEquals(2, topDocs.ScoreDocs[2].Doc);
        AssertEquals(20, (int)((FieldDoc)topDocs.ScoreDocs[2]).Fields.GetValue(0));

        // Sort by descending, with smaller missing value
        sortField = new ToParentBlockJoinSortField("sort_val", SortFieldType.Int, true, 5, null, parentFilter, childFilter);
        topDocs = searcher.Search(query, 10, new Sort(sortField));
        AssertEquals(3, topDocs.TotalHits.Value);
        AssertEquals(3, topDocs.ScoreDocs.Length);
        AssertEquals(2, topDocs.ScoreDocs[0].Doc);
        AssertEquals(40, (int)((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0));
        AssertEquals(5, topDocs.ScoreDocs[1].Doc);
        AssertEquals(30, (int)((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0));
        AssertEquals(8, topDocs.ScoreDocs[2].Doc);
        AssertEquals(5, (int)((FieldDoc)topDocs.ScoreDocs[2]).Fields.GetValue(0));

        // Sort by ascending, with greater missing value
        sortField = new ToParentBlockJoinSortField("sort_val", SortFieldType.Int, false, 100, null, parentFilter, childFilter);
        topDocs = searcher.Search(query, 10, new Sort(sortField));
        AssertEquals(3, topDocs.TotalHits.Value);
        AssertEquals(3, topDocs.ScoreDocs.Length);
        AssertEquals(5, topDocs.ScoreDocs[0].Doc);
        AssertEquals(10, (int)((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0));
        AssertEquals(2, topDocs.ScoreDocs[1].Doc);
        AssertEquals(20, (int)((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0));
        AssertEquals(8, topDocs.ScoreDocs[2].Doc);
        AssertEquals(100, (int)((FieldDoc)topDocs.ScoreDocs[2]).Fields.GetValue(0));

        // Sort descending with greater missing value
        sortField = new ToParentBlockJoinSortField("sort_val", SortFieldType.Int, true, 100, null, parentFilter, childFilter);
        topDocs = searcher.Search(query, 10, new Sort(sortField));
        AssertEquals(3, topDocs.TotalHits.Value);
        AssertEquals(3, topDocs.ScoreDocs.Length);
        AssertEquals(8, topDocs.ScoreDocs[0].Doc);
        AssertEquals(100, (int)((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0));
        AssertEquals(2, topDocs.ScoreDocs[1].Doc);
        AssertEquals(40, (int)((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0));
        AssertEquals(5, topDocs.ScoreDocs[2].Doc);
        AssertEquals(30, (int)((FieldDoc)topDocs.ScoreDocs[2]).Fields.GetValue(0));

        searcher.IndexReader.Dispose();
        dir.Dispose();
    }

    public virtual void TestChildMissingValueNestedSorting()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);

        // Parent A (doc 2): one child with value, one child without
        IList<Document> docs = new List<Document>();
        Document document = new Document();
        document.Add(new StringField("child", "true", Field.Store.No));
        document.Add(new NumericDocValuesField("sort_numeric_val", 30));
        document.Add(new SortedDocValuesField("sort_string_val", new BytesRef("30")));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("child", "true", Field.Store.No));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("__type", "parent", Field.Store.No));
        docs.Add(document);
        w.AddDocuments(docs);
        w.Commit();

        // Parent B (doc 5): all children with values
        docs.Clear();
        document = new Document();
        document.Add(new StringField("child", "true", Field.Store.No));
        document.Add(new NumericDocValuesField("sort_numeric_val", 20));
        document.Add(new SortedDocValuesField("sort_string_val", new BytesRef("20")));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("child", "true", Field.Store.No));
        document.Add(new NumericDocValuesField("sort_numeric_val", 40));
        document.Add(new SortedDocValuesField("sort_string_val", new BytesRef("40")));
        docs.Add(document);
        document = new Document();
        document.Add(new StringField("__type", "parent", Field.Store.No));
        docs.Add(document);
        w.AddDocuments(docs);
        w.Commit();

        IndexSearcher searcher = new IndexSearcher(DirectoryReader.Open(w.w));
        w.Dispose();
        IBitSetProducer parentFilter = new QueryBitSetProducer(new TermQuery(new Term("__type", "parent")));
        CheckJoinIndex.Check(searcher.IndexReader, parentFilter);
        IBitSetProducer childFilter = new QueryBitSetProducer(new TermQuery(new Term("child", "true")));
        ToParentBlockJoinQuery query = new ToParentBlockJoinQuery(new TermQuery(new Term("child", "true")), parentFilter, ScoreMode.None);

        // Sort by ascending with a smaller missing value
        ToParentBlockJoinSortField sortField = new ToParentBlockJoinSortField("sort_numeric_val", SortFieldType.Int, false, null, 5, parentFilter, childFilter);
        TopFieldDocs topDocs = searcher.Search(query, 10, new Sort(sortField));
        AssertEquals(2, topDocs.TotalHits.Value);
        AssertEquals(2, topDocs.ScoreDocs.Length);
        AssertEquals(2, topDocs.ScoreDocs[0].Doc);
        AssertEquals(5, (int)((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0));
        AssertEquals(5, topDocs.ScoreDocs[1].Doc);
        AssertEquals(20, (int)((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0));

        // Sort by descending with a smaller missing value
        sortField = new ToParentBlockJoinSortField("sort_numeric_val", SortFieldType.Int, true, null, 5, parentFilter, childFilter);
        topDocs = searcher.Search(query, 10, new Sort(sortField));
        AssertEquals(2, topDocs.TotalHits.Value);
        AssertEquals(2, topDocs.ScoreDocs.Length);
        AssertEquals(5, topDocs.ScoreDocs[0].Doc);
        AssertEquals(40, (int)((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0));
        AssertEquals(2, topDocs.ScoreDocs[1].Doc);
        AssertEquals(30, (int)((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0));

        // Sort by ascending with a greater missing value
        sortField = new ToParentBlockJoinSortField("sort_numeric_val", SortFieldType.Int, false, null, 50, parentFilter, childFilter);
        topDocs = searcher.Search(query, 10, new Sort(sortField));
        AssertEquals(2, topDocs.TotalHits.Value);
        AssertEquals(2, topDocs.ScoreDocs.Length);
        AssertEquals(5, topDocs.ScoreDocs[0].Doc);
        AssertEquals(20, (int)((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0));
        AssertEquals(2, topDocs.ScoreDocs[1].Doc);
        AssertEquals(30, (int)((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0));

        // Sort by descending with a greater missing value
        sortField = new ToParentBlockJoinSortField("sort_numeric_val", SortFieldType.Int, true, null, 50, parentFilter, childFilter);
        topDocs = searcher.Search(query, 10, new Sort(sortField));
        AssertEquals(2, topDocs.TotalHits.Value);
        AssertEquals(2, topDocs.ScoreDocs.Length);
        AssertEquals(2, topDocs.ScoreDocs[0].Doc);
        AssertEquals(50, (int)((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0));
        AssertEquals(5, topDocs.ScoreDocs[1].Doc);
        AssertEquals(40, (int)((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0));

        // Sort by ascending with a null child missing value, which skips children without a value
        sortField = new ToParentBlockJoinSortField("sort_string_val", SortFieldType.String, false, null, null, parentFilter, childFilter);
        topDocs = searcher.Search(query, 10, new Sort(sortField));
        AssertEquals(2, topDocs.TotalHits.Value);
        AssertEquals(2, topDocs.ScoreDocs.Length);
        AssertEquals(5, topDocs.ScoreDocs[0].Doc);
        AssertEquals("20", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(2, topDocs.ScoreDocs[1].Doc);
        AssertEquals("30", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0)).Utf8ToString());

        // Sort by ascending with missing values first in child level
        sortField = new ToParentBlockJoinSortField("sort_string_val", SortFieldType.String, false, null, SortField.StringFirst, parentFilter, childFilter);
        topDocs = searcher.Search(query, 10, new Sort(sortField));
        AssertEquals(2, topDocs.TotalHits.Value);
        AssertEquals(2, topDocs.ScoreDocs.Length);
        AssertEquals(2, topDocs.ScoreDocs[0].Doc);
        AssertNull(((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0));
        AssertEquals(5, topDocs.ScoreDocs[1].Doc);
        AssertEquals("20", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0)).Utf8ToString());

        // Sort by descending with missing values last in child level and last in
        sortField = new ToParentBlockJoinSortField("sort_string_val", SortFieldType.String, false, null, SortField.StringLast, parentFilter, childFilter);
        topDocs = searcher.Search(query, 10, new Sort(sortField));
        AssertEquals(2, topDocs.TotalHits.Value);
        AssertEquals(2, topDocs.ScoreDocs.Length);
        AssertEquals(5, topDocs.ScoreDocs[0].Doc);
        AssertEquals("20", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(2, topDocs.ScoreDocs[1].Doc);
        AssertEquals("30", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0)).Utf8ToString());

        // Sort by ascending with missing values first in child level and reverse order in parent
        sortField = new ToParentBlockJoinSortField("sort_string_val", SortFieldType.String, true, false, null, SortField.StringFirst, parentFilter, childFilter);
        topDocs = searcher.Search(query, 10, new Sort(sortField));
        AssertEquals(2, topDocs.TotalHits.Value);
        AssertEquals(2, topDocs.ScoreDocs.Length);
        AssertEquals(5, topDocs.ScoreDocs[0].Doc);
        AssertEquals("20", ((BytesRef)((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0)).Utf8ToString());
        AssertEquals(2, topDocs.ScoreDocs[1].Doc);
        AssertNull(((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0));

        searcher.IndexReader.Dispose();
        dir.Dispose();
    }

    public virtual void TestChildMissingValueWithFilteredSiblingsAndMissingSelected()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);

        // Parent doc 2: one child with a value and one sibling that does not match the child filter
        w.AddDocuments(ListUtils.Of(Child(30), Doc("child", "false"), Doc("__type", "parent")));
        // Parent doc 5: all children have values
        w.AddDocuments(ListUtils.Of(Child(20), Child(40), Doc("__type", "parent")));
        // Parent doc 8: one child with a value and one child without
        w.AddDocuments(ListUtils.Of(Child(35), Doc("child", "true"), Doc("__type", "parent")));

        IndexSearcher searcher = NewSearcher(w.GetReader());
        w.Dispose();
        IBitSetProducer parentFilter = new QueryBitSetProducer(new TermQuery(new Term("__type", "parent")));
        CheckJoinIndex.Check(searcher.IndexReader, parentFilter);
        IBitSetProducer childFilter = new QueryBitSetProducer(new TermQuery(new Term("child", "true")));
        ToParentBlockJoinQuery query = new ToParentBlockJoinQuery(new TermQuery(new Term("child", "true")), parentFilter, ScoreMode.None);

        // The filtered-out sibling of parent 2 must not be treated as a child with a missing value. A
        // null STRING child missing value skips children without a value, like for numerics.
        ToParentBlockJoinSortField sortField = new ToParentBlockJoinSortField("sort_numeric_val", SortFieldType.Int, false, null, 5, parentFilter, childFilter);
        AssertSorted(searcher.Search(query, 10, new Sort(sortField)), 8, 5, 5, 20, 2, 30);

        sortField = new ToParentBlockJoinSortField("sort_string_val", SortFieldType.String, false, null, null, parentFilter, childFilter);
        AssertSorted(searcher.Search(query, 10, new Sort(sortField)), 5, "20", 2, "30", 8, "35");

        // A missing child value selected by MAX: parent 8 has no value and uses the parent missing
        // value
        sortField = new ToParentBlockJoinSortField("sort_string_val", SortFieldType.String, true, SortField.StringLast, SortField.StringLast, parentFilter, childFilter);
        AssertSorted(searcher.Search(query, 10, new Sort(sortField)), 8, null, 5, "40", 2, "30");

        // A missing child value not selected by MAX
        sortField = new ToParentBlockJoinSortField("sort_string_val", SortFieldType.String, true, SortField.StringLast, SortField.StringFirst, parentFilter, childFilter);
        AssertSorted(searcher.Search(query, 10, new Sort(sortField)), 5, "40", 8, "35", 2, "30");

        searcher.IndexReader.Dispose();
        dir.Dispose();
    }

    private static Document Child(int value)
    {
        Document document = Doc("child", "true");
        document.Add(new NumericDocValuesField("sort_numeric_val", value));
        document.Add(new SortedDocValuesField("sort_string_val", new BytesRef(JavaText.Format(value))));
        return document;
    }

    private static Document Doc(string field, string value)
    {
        Document document = new Document();
        document.Add(new StringField(field, value, Field.Store.No));
        return document;
    }

    /// <summary>
    /// Asserts hits as alternating (doc, sort value) pairs.
    /// </summary>
    private static void AssertSorted(TopFieldDocs topDocs, params object[] expected)
    {
        AssertEquals(expected.Length / 2, topDocs.ScoreDocs.Length);
        for (int i = 0; i < topDocs.ScoreDocs.Length; i++)
        {
            FieldDoc hit = (FieldDoc)topDocs.ScoreDocs[i];
            AssertEquals(expected[2 * i], hit.Doc);
            object value = hit.Fields.GetValue(0);
            if (value is BytesRef bytes)
            {
                value = bytes.Utf8ToString();
            }

            AssertEquals(expected[2 * i + 1], value);
        }
    }

    private ToParentBlockJoinSortField NotEqual(ToParentBlockJoinSortField old, Func<ToParentBlockJoinSortField> create)
    {
        ToParentBlockJoinSortField newObj = create();
        AssertFalse(old.Equals(newObj));
        AssertNotSame(old, newObj);
        ToParentBlockJoinSortField bro = create();
        AssertEquals(newObj, bro);
        AssertEquals(newObj.GetHashCode(), bro.GetHashCode());
        AssertNotSame(bro, newObj);

        AssertFalse(old.Equals(bro));
        return newObj;
    }
}
