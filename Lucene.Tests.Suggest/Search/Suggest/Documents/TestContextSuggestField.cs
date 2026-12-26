using Lucene.Analysis;
using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Standard;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Search.Suggest.Documents.TestSuggestField;
using static Lucene.Tests.Analysis.BaseTokenStreamTestCase;

namespace Lucene.Search.Suggest.Documents;

public class TestContextSuggestField : LuceneTestCase
{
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

    public virtual void TestEmptySuggestion()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            new ContextSuggestField("suggest_field", "", 1, "type1");
        });
        AssertTrue(expected.Message.Contains("value"));
    }

    public virtual void TestReservedChars()
    {
        CharsRefBuilder charsRefBuilder = new CharsRefBuilder();
        charsRefBuilder.Append("sugg");
        charsRefBuilder.SetCharAt(2, (char)ContextSuggestField.ContextSeparator);

        Analyzer analyzer = new MockAnalyzer(Random());
        Document document = new Document();
        using (RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "name")))
        {
            // exception should be thrown for context value containing CONTEXT_SEPARATOR
            ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
            {
                document.Add(new ContextSuggestField("name", "sugg", 1, charsRefBuilder.ToString()));
                iw.AddDocument(document);
                iw.Commit();
            });
            AssertTrue(expected.Message.Contains("[0x1d]"));
        }

        document.Clear();

        using (RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "name")))
        {
            // exception should be thrown for context value containing CONTEXT_SEPARATOR
            ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
            {
                document.Add(new ContextSuggestField("name", charsRefBuilder.ToString(), 1, "sugg"));
                iw.AddDocument(document);
                iw.Commit(false);
            });
            AssertTrue(expected.Message.Contains("[0x1d]"));
        }
    }

    public virtual void TestTokenStream()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        ContextSuggestField field = new ContextSuggestField("field", "input", 1, "context1", "context2");
        BytesRef surfaceForm = new BytesRef("input");
        MemoryStream byteArrayOutputStream = new MemoryStream();
        using (OutputStreamDataOutput output = new OutputStreamDataOutput(byteArrayOutputStream))
        {
            output.WriteVInt(surfaceForm.Length);
            output.WriteBytes(surfaceForm.Bytes, surfaceForm.Offset, surfaceForm.Length);
            output.WriteVInt(1 + 1);
            output.WriteByte(ContextSuggestField.Type);
        }

        BytesRef payload = new BytesRef(byteArrayOutputStream.ToArray());
        string[] expectedOutputs = new string[2];
        CharsRefBuilder builder = new CharsRefBuilder();
        builder.Append("context1");
        builder.Append(((char)ContextSuggestField.ContextSeparator));
        builder.Append((char)ConcatenateGraphFilter.SepLabel);
        builder.Append("input");
        expectedOutputs[0] = builder.ToCharsRef().ToString();
        builder.Clear();
        builder.Append("context2");
        builder.Append(((char)ContextSuggestField.ContextSeparator));
        builder.Append((char)ConcatenateGraphFilter.SepLabel);
        builder.Append("input");
        expectedOutputs[1] = builder.ToCharsRef().ToString();
        TokenStream stream = new TestSuggestField.PayloadAttrToTypeAttrFilter(field.GetTokenStream(analyzer, null));
        AssertTokenStreamContents(stream, expectedOutputs, null, null, new string[] { payload.Utf8ToString(), payload.Utf8ToString() }, new int[] { 1, 0 }, null, null);

        CompletionAnalyzer completionAnalyzer = new CompletionAnalyzer(analyzer);
        stream = new TestSuggestField.PayloadAttrToTypeAttrFilter(field.GetTokenStream(completionAnalyzer, null));
        AssertTokenStreamContents(stream, expectedOutputs, null, null, new string[] { payload.Utf8ToString(), payload.Utf8ToString() }, new int[] { 1, 0 }, null, null);
    }

    public virtual void TestMixedSuggestFields()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Document document = new Document();
        document.Add(new SuggestField("suggest_field", "suggestion1", 4));
        document.Add(new ContextSuggestField("suggest_field", "suggestion2", 3));

        using (RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field")))
        {
            // mixing suggest field types for same field name should error out
            ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
            {
                iw.AddDocument(document);
                iw.Commit(false);
            });
            AssertTrue(expected.Message.Contains("mixed types"));
        }
    }

    public virtual void TestWithSuggestFields()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field", "context_suggest_field"));
        Document document = new Document();

        document.Add(new SuggestField("suggest_field", "suggestion1", 4));
        document.Add(new SuggestField("suggest_field", "suggestion2", 3));
        document.Add(new SuggestField("suggest_field", "suggestion3", 2));
        document.Add(new ContextSuggestField("context_suggest_field", "suggestion1", 4, "type1"));
        document.Add(new ContextSuggestField("context_suggest_field", "suggestion2", 3, "type2"));
        document.Add(new ContextSuggestField("context_suggest_field", "suggestion3", 2, "type3"));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new SuggestField("suggest_field", "suggestion4", 1));
        document.Add(new ContextSuggestField("context_suggest_field", "suggestion4", 1, "type4"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);

        CompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "sugg"));
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 10, false);
        AssertSuggestions(suggest, new Entry("suggestion1", 4), new Entry("suggestion2", 3), new Entry("suggestion3", 2), new Entry("suggestion4", 1));

        query = new PrefixCompletionQuery(analyzer, new Term("context_suggest_field", "sugg"));
        suggest = suggestIndexSearcher.Suggest(query, 10, false);
        AssertSuggestions(suggest, new Entry("suggestion1", "type1", 4), new Entry("suggestion2", "type2", 3), new Entry("suggestion3", "type3", 2), new Entry("suggestion4", "type4", 1));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestCompletionAnalyzer()
    {
        CompletionAnalyzer completionAnalyzer = new CompletionAnalyzer(new StandardAnalyzer(), true, true);
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(completionAnalyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new ContextSuggestField("suggest_field", "suggestion1", 4, "type1"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion2", 3, "type2"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion3", 2, "type3"));
        iw.AddDocument(document);
        document = new Document();
        document.Add(new ContextSuggestField("suggest_field", "suggestion4", 1, "type4"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        ContextQuery query = new ContextQuery(new PrefixCompletionQuery(completionAnalyzer, new Term("suggest_field", "sugg")));
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 4, false);
        AssertSuggestions(suggest, new Entry("suggestion1", "type1", 4), new Entry("suggestion2", "type2", 3), new Entry("suggestion3", "type3", 2), new Entry("suggestion4", "type4", 1));
        query.AddContext("type1");
        suggest = suggestIndexSearcher.Suggest(query, 4, false);
        AssertSuggestions(suggest, new Entry("suggestion1", "type1", 4));
        reader.Dispose();
        iw.Dispose();
    }
}
