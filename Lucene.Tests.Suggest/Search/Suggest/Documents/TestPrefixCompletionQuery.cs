using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Search.DocIdSetIterator;
using static Lucene.Search.Suggest.Documents.TestSuggestField;

namespace Lucene.Search.Suggest.Documents;

public class TestPrefixCompletionQuery : LuceneTestCase
{
    private class NumericRangeBitsProducer : BitsProducer
    {
        private readonly string field;
        private readonly long min, max;

        public NumericRangeBitsProducer(string field, long min, long max)
        {
            this.field = field;
            this.min = min;
            this.max = max;
        }

        public override string ToString()
        {
            return field + "[" + min + ".." + max + "]";
        }

        public override bool Equals(object obj)
        {
            if (obj == null || GetType() != obj.GetType())
            {
                return false;
            }

            NumericRangeBitsProducer that = (NumericRangeBitsProducer)obj;
            return field.Equals(that.field) && min == that.min && max == that.max;
        }

        public override int GetHashCode()
        {
            return Objects.Hash(GetType(), field, min, max);
        }

        public override IBits GetBits(LeafReaderContext context)
        {
            int maxDoc = context.Reader.MaxDoc;
            FixedBitSet bits = new FixedBitSet(maxDoc);
            SortedNumericDocValues values = DocValues.GetSortedNumeric(context.Reader, field);
            int docID;
            while ((docID = values.NextDoc()) != NoMoreDocs)
            {
                int count = values.DocValueCount;
                for (int i = 0; i < count; ++i)
                {
                    long v = values.NextValue();
                    if (v >= min && v <= max)
                    {
                        bits.Set(docID);
                        break;
                    }
                }
            }

            return bits;
        }
    }

    public Directory Dir;

    public override void SetUp()
    {
        base.SetUp();
        Dir = NewDirectory();
    }

    public override void TearDown()
    {
        Dir?.Dispose();
        base.TearDown();
    }

    public virtual void TestSimple()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new SuggestField("suggest_field", "abc", 3));
        document.Add(new SuggestField("suggest_field", "abd", 4));
        document.Add(new SuggestField("suggest_field", "The Foo Fighters", 2));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new SuggestField("suggest_field", "abcdd", 5));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "ab"));
        TopSuggestDocs lookupDocs = suggestIndexSearcher.Suggest(query, 3, false);
        AssertSuggestions(lookupDocs, new Entry("abcdd", 5), new Entry("abd", 4), new Entry("abc", 3));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestEmptyPrefixQuery()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();
        document.Add(new SuggestField("suggest_field", "suggestion1", 1));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", ""));

        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 5, false);
        AssertEquals(0, suggest.ScoreDocs.Length);

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestMostlyFilteredOutDocuments()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        int num = Math.Min(1000, AtLeast(10));
        for (int i = 0; i < num; i++)
        {
            Document document = new Document();
            document.Add(new SuggestField("suggest_field", "abc_" + i, i));
            document.Add(new NumericDocValuesField("filter_int_fld", i));
            iw.AddDocument(document);

            if (Usually())
            {
                iw.Commit();
            }
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher indexSearcher = new SuggestIndexSearcher(reader);

        int topScore = num / 2;
        BitsProducer filter = new NumericRangeBitsProducer("filter_int_fld", 0, topScore);
        PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "abc_"), filter);
        // if at most half of the top scoring documents have been filtered out
        // the search should be admissible for a single segment
        TopSuggestDocs suggest = indexSearcher.Suggest(query, num, false);
        AssertTrue(suggest.TotalHits.Value >= 1);
        AssertEquals("abc_" + topScore, suggest.ScoreLookupDocs()[0].Key.ToString());
        AssertEquals((float)topScore, suggest.ScoreLookupDocs()[0].Score, 0);

        filter = new NumericRangeBitsProducer("filter_int_fld", 0, 0);
        query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "abc_"), filter);
        // if more than half of the top scoring documents have been filtered out
        // search is not admissible, so # of suggestions requested is num instead of 1
        suggest = indexSearcher.Suggest(query, num, false);
        AssertSuggestions(suggest, new Entry("abc_0", 0));

        filter = new NumericRangeBitsProducer("filter_int_fld", num - 1, num - 1);
        query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "abc_"), filter);
        // if only lower scoring documents are filtered out
        // search is admissible
        suggest = indexSearcher.Suggest(query, 1, false);
        AssertSuggestions(suggest, new Entry("abc_" + (num - 1), num - 1));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestDocFiltering()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));

        Document document = new Document();
        document.Add(new NumericDocValuesField("filter_int_fld", 9));
        document.Add(new SuggestField("suggest_field", "apples", 3));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new NumericDocValuesField("filter_int_fld", 10));
        document.Add(new SuggestField("suggest_field", "applle", 4));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new NumericDocValuesField("filter_int_fld", 4));
        document.Add(new SuggestField("suggest_field", "apple", 5));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher indexSearcher = new SuggestIndexSearcher(reader);

        // suggest without filter
        PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "app"));
        TopSuggestDocs suggest = indexSearcher.Suggest(query, 3, false);
        AssertSuggestions(suggest, new Entry("apple", 5), new Entry("applle", 4), new Entry("apples", 3));

        // suggest with filter
        BitsProducer filter = new NumericRangeBitsProducer("filter_int_fld", 5, 12);
        query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "app"), filter);
        suggest = indexSearcher.Suggest(query, 3, false);
        AssertSuggestions(suggest, new Entry("applle", 4), new Entry("apples", 3));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestAnalyzerDefaults()
    {
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Whitespace, true, MockTokenFilter.EnglishStopset);
        CompletionAnalyzer completionAnalyzer = new CompletionAnalyzer(analyzer);
        string field = GetTestName();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(completionAnalyzer, field));
        Document document = new Document();
        document.Add(new SuggestField(field, "foobar", 7));
        document.Add(new SuggestField(field, "foo bar", 8));
        document.Add(new SuggestField(field, "the fo", 9));
        document.Add(new SuggestField(field, "the foo bar", 10));
        document.Add(new SuggestField(field, "foo the bar", 11)); // middle stopword
        document.Add(new SuggestField(field, "baz the", 12)); // trailing stopword

        iw.AddDocument(document);

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher indexSearcher = new SuggestIndexSearcher(reader);
        CompletionQuery query = new PrefixCompletionQuery(completionAnalyzer, new Term(field, "fo"));
        TopSuggestDocs suggest = indexSearcher.Suggest(query, 9, false); // matches all with "fo*"
        AssertSuggestions(suggest, new Entry("foo the bar", 11), new Entry("foo bar", 8), new Entry("foobar", 7));
        // with leading stopword
        query = new PrefixCompletionQuery(completionAnalyzer, new Term(field, "the fo")); // becomes "_ fo*"
        suggest = indexSearcher.Suggest(query, 9, false);
        AssertSuggestions(suggest, new Entry("the foo bar", 10), new Entry("the fo", 9));
        // with middle stopword
        query = new PrefixCompletionQuery(completionAnalyzer, new Term(field, "foo the bar")); // becomes "foo _ bar*"
        suggest = indexSearcher.Suggest(query, 9, false);
        AssertSuggestions(suggest, new Entry("foo the bar", 11));
        // no space
        query = new PrefixCompletionQuery(completionAnalyzer, new Term(field, "foob"));
        suggest = indexSearcher.Suggest(query, 9, false);
        AssertSuggestions(suggest, new Entry("foobar", 7));
        // surrounding stopwords
        query = new PrefixCompletionQuery(completionAnalyzer, new Term(field, "the baz the")); // becomes "_ baz _"
        suggest = indexSearcher.Suggest(query, 4, false);
        AssertSuggestions(suggest);
        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestAnalyzerWithoutSeparator()
    {
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Whitespace, true, MockTokenFilter.EnglishStopset);
        // note: when we don't preserve separators, the choice of preservePosInc is irrelevant
        CompletionAnalyzer completionAnalyzer = new CompletionAnalyzer(analyzer, false, Random().NextBoolean());
        string field = GetTestName();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(completionAnalyzer, field));
        Document document = new Document();
        document.Add(new SuggestField(field, "foobar", 7));
        document.Add(new SuggestField(field, "foo bar", 8));
        document.Add(new SuggestField(field, "the fo", 9));
        document.Add(new SuggestField(field, "the foo bar", 10));
        document.Add(new SuggestField(field, "foo the bar", 11)); // middle stopword
        document.Add(new SuggestField(field, "baz the", 12)); // trailing stopword

        iw.AddDocument(document);

        // note we use the completionAnalyzer with the queries (instead of input analyzer) because of
        // non-default settings
        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher indexSearcher = new SuggestIndexSearcher(reader);
        CompletionQuery query = new PrefixCompletionQuery(completionAnalyzer, new Term(field, "fo"));
        TopSuggestDocs suggest = indexSearcher.Suggest(query, 9, false); // matches all with fo
        AssertSuggestions(suggest, new Entry("foo the bar", 11), new Entry("the foo bar", 10), new Entry("the fo", 9), new Entry("foo bar", 8), new Entry("foobar", 7));
        // with leading stopword
        query = new PrefixCompletionQuery(completionAnalyzer, new Term(field, "the fo")); // becomes "fo*"
        suggest = indexSearcher.Suggest(query, 9, false);
        AssertSuggestions(suggest, new Entry("foo the bar", 11), new Entry("the foo bar", 10), new Entry("the fo", 9), new Entry("foo bar", 8), new Entry("foobar", 7));
        // with middle stopword
        query = new PrefixCompletionQuery(completionAnalyzer, new Term(field, "foo the bar")); // becomes "foobar*"
        suggest = indexSearcher.Suggest(query, 9, false);
        AssertSuggestions(suggest, new Entry("foo the bar", 11), new Entry("the foo bar", 10), new Entry("foo bar", 8), new Entry("foobar", 7));
        // no space
        query = new PrefixCompletionQuery(completionAnalyzer, new Term(field, "foob"));
        suggest = indexSearcher.Suggest(query, 9, false); // no separators, thus match several
        AssertSuggestions(suggest, new Entry("foo the bar", 11), new Entry("the foo bar", 10), new Entry("foo bar", 8), new Entry("foobar", 7));
        // surrounding stopwords
        query = new PrefixCompletionQuery(completionAnalyzer, new Term(field, "the baz the")); // becomes "baz*"
        suggest = indexSearcher.Suggest(query, 4, false); // stopwords in query get removed so we match
        AssertSuggestions(suggest, new Entry("baz the", 12));
        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestAnalyzerNoPreservePosInc()
    {
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Whitespace, true, MockTokenFilter.EnglishStopset);
        CompletionAnalyzer completionAnalyzer = new CompletionAnalyzer(analyzer, true, false);
        string field = GetTestName();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(completionAnalyzer, field));
        Document document = new Document();
        document.Add(new SuggestField(field, "foobar", 7));
        document.Add(new SuggestField(field, "foo bar", 8));
        document.Add(new SuggestField(field, "the fo", 9));
        document.Add(new SuggestField(field, "the foo bar", 10));
        document.Add(new SuggestField(field, "foo the bar", 11)); // middle stopword
        document.Add(new SuggestField(field, "baz the", 12)); // trailing stopword

        iw.AddDocument(document);

        // note we use the completionAnalyzer with the queries (instead of input analyzer) because of
        // non-default settings
        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher indexSearcher = new SuggestIndexSearcher(reader);
        CompletionQuery query = new PrefixCompletionQuery(completionAnalyzer, new Term(field, "fo"));
        TopSuggestDocs suggest = indexSearcher.Suggest(query, 9, false); // matches all with fo
        AssertSuggestions(suggest, new Entry("foo the bar", 11), new Entry("the foo bar", 10), new Entry("the fo", 9), new Entry("foo bar", 8), new Entry("foobar", 7));
        // with leading stopword
        query = new PrefixCompletionQuery(completionAnalyzer, new Term(field, "the fo")); // becomes "fo*"
        suggest = indexSearcher.Suggest(query, 9, false);
        AssertSuggestions(suggest, new Entry("foo the bar", 11), new Entry("the foo bar", 10), new Entry("the fo", 9), new Entry("foo bar", 8), new Entry("foobar", 7));
        // with middle stopword
        query = new PrefixCompletionQuery(completionAnalyzer, new Term(field, "foo the bar")); // becomes "foo bar*"
        suggest = indexSearcher.Suggest(query, 9, false);
        AssertSuggestions(suggest, new Entry("foo the bar", 11), new Entry("the foo bar", 10), new Entry("foo bar", 8)); // no foobar
        // no space
        query = new PrefixCompletionQuery(completionAnalyzer, new Term(field, "foob"));
        suggest = indexSearcher.Suggest(query, 4, false); // separators, thus only match "foobar"
        AssertSuggestions(suggest, new Entry("foobar", 7));
        // surrounding stopwords
        query = new PrefixCompletionQuery(completionAnalyzer, new Term(field, "the baz the")); // becomes "baz*"
        suggest = indexSearcher.Suggest(query, 4, false); // stopwords in query get removed so we match
        AssertSuggestions(suggest, new Entry("baz the", 12));
        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestGhostField()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriter iw = new IndexWriter(Dir, IwcWithSuggestField(analyzer, "suggest_field", "suggest_field2", "suggest_field3"));

        Document document = new Document();
        document.Add(new StringField("id", "0", Field.Store.No));
        document.Add(new SuggestField("suggest_field", "apples", 3));
        iw.AddDocument(document);
        // need another document so whole segment isn't deleted
        iw.AddDocument(new Document());
        iw.Commit();

        document = new Document();
        document.Add(new StringField("id", "1", Field.Store.No));
        document.Add(new SuggestField("suggest_field2", "apples", 3));
        iw.AddDocument(document);
        iw.Commit();

        iw.DeleteDocuments(new Term("id", "0"));
        // first force merge is OK
        iw.ForceMerge(1);

        // second force merge causes MultiFields to include "suggest_field" in its iteration, yet a null
        // Terms is returned (no documents have
        // this field anymore)
        iw.AddDocument(new Document());
        iw.ForceMerge(1);

        DirectoryReader reader = DirectoryReader.Open(iw);
        SuggestIndexSearcher indexSearcher = new SuggestIndexSearcher(reader);

        PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "app"));
        AssertEquals(0, indexSearcher.Suggest(query, 3, false).TotalHits.Value);

        query = new PrefixCompletionQuery(analyzer, new Term("suggest_field2", "app"));
        AssertSuggestions(indexSearcher.Suggest(query, 3, false), new Entry("apples", 3));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestEmptyPrefixContextQuery()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();
        document.Add(new ContextSuggestField("suggest_field", "suggestion", 1, "type"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        ContextQuery query = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("suggest_field", "")));
        query.AddContext("type", 1);

        // Ensure that context queries optimize an empty prefix to a fully empty automaton.
        CompletionWeight weight = (CompletionWeight)query.CreateWeight(suggestIndexSearcher, ScoreMode.Complete, 1.0F);
        AssertEquals(0, weight.Automaton.NumStates);

        // Check that there are no suggestions.
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 5, false);
        AssertEquals(0, suggest.ScoreDocs.Length);

        reader.Dispose();
        iw.Dispose();
    }
}
