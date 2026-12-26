using System.Text;
using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries;
using Lucene.Queries.Function;
using Lucene.Search.Highlight;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search.VectorHighlight;

public class TestFastVectorHighlighter : LuceneTestCase
{
    public virtual void TestSimpleHighlightTest()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType type = new FieldType(TextField.TypeStored);
        type.StoreTermVectorOffsets = true;
        type.StoreTermVectorPositions = true;
        type.StoreTermVectors = true;
        type.Freeze();
        Field field = new Field("field", "This is a test where foo is highlighted and should be highlighted", type);

        doc.Add(field);
        writer.AddDocument(doc);
        FastVectorHighlighter highlighter = new FastVectorHighlighter();

        IndexReader reader = DirectoryReader.Open(writer);
        int docId = 0;
        FieldQuery fieldQuery = highlighter.GetFieldQuery(new TermQuery(new Term("field", "foo")), reader);
        string[] bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 54, 1);
        // highlighted results are centered
        AssertEquals("This is a test where <b>foo</b> is highlighted and should be highlighted", bestFragments[0]);
        bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 52, 1);
        AssertEquals("This is a test where <b>foo</b> is highlighted and should be", bestFragments[0]);
        bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 30, 1);
        AssertEquals("a test where <b>foo</b> is highlighted", bestFragments[0]);
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestFunctionScoreQueryHighlight()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType type = new FieldType(TextField.TypeStored);
        type.StoreTermVectorOffsets = true;
        type.StoreTermVectorPositions = true;
        type.StoreTermVectors = true;
        type.Freeze();
        Field field = new Field("field", "This is a test where foo is highlighted and should be highlighted", type);

        doc.Add(field);
        writer.AddDocument(doc);
        FastVectorHighlighter highlighter = new FastVectorHighlighter();

        IndexReader reader = DirectoryReader.Open(writer);
        int docId = 0;
        FieldQuery fieldQuery = highlighter.GetFieldQuery(new FunctionScoreQuery(new TermQuery(new Term("field", "foo")), DoubleValuesSource.Constant(1)), reader);
        string[] bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 54, 1);
        // highlighted results are centered
        AssertEquals("This is a test where <b>foo</b> is highlighted and should be highlighted", bestFragments[0]);
        bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 52, 1);
        AssertEquals("This is a test where <b>foo</b> is highlighted and should be", bestFragments[0]);
        bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 30, 1);
        AssertEquals("a test where <b>foo</b> is highlighted", bestFragments[0]);
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestPhraseHighlightLongTextTest()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType type = new FieldType(TextField.TypeStored);
        type.StoreTermVectorOffsets = true;
        type.StoreTermVectorPositions = true;
        type.StoreTermVectors = true;
        type.Freeze();
        Field text = new Field("text", "Netscape was the general name for a series of web browsers originally produced by Netscape Communications Corporation, now a subsidiary of AOL The original browser was once the dominant browser in terms of usage share, but as a result of the first browser war it lost virtually all of its share to Internet Explorer Netscape was discontinued and support for all Netscape browsers and client products was terminated on March 1, 2008 Netscape Navigator was the name of Netscape\u0027s web browser from versions 1.0 through 4.8 The first beta release versions of the browser were released in 1994 and known as Mosaic and then Mosaic Netscape until a legal challenge from the National Center for Supercomputing Applications (makers of NCSA Mosaic, which many of Netscape\u0027s founders used to develop), led to the name change to Netscape Navigator The company\u0027s name also changed from Mosaic Communications Corporation to Netscape Communications Corporation The browser was easily the most advanced...", type);
        doc.Add(text);
        writer.AddDocument(doc);
        FastVectorHighlighter highlighter = new FastVectorHighlighter();
        IndexReader reader = DirectoryReader.Open(writer);
        int docId = 0;
        string field = "text";
        {
            BooleanQuery.Builder query = new BooleanQuery.Builder();
            query.Add(new TermQuery(new Term(field, "internet")), Occur.Must);
            query.Add(new TermQuery(new Term(field, "explorer")), Occur.Must);
            FieldQuery fieldQuery = highlighter.GetFieldQuery(query.Build(), reader);
            string[] bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, field, 128, 1);
            // highlighted results are centered
            AssertEquals(1, bestFragments.Length);
            AssertEquals("first browser war it lost virtually all of its share to <b>Internet</b> <b>Explorer</b> Netscape was discontinued and support for all Netscape browsers", bestFragments[0]);
        }

        {
            PhraseQuery query = new PhraseQuery(field, "internet", "explorer");
            FieldQuery fieldQuery = highlighter.GetFieldQuery(query, reader);
            string[] bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, field, 128, 1);
            // highlighted results are centered
            AssertEquals(1, bestFragments.Length);
            AssertEquals("first browser war it lost virtually all of its share to <b>Internet Explorer</b> Netscape was discontinued and support for all Netscape browsers", bestFragments[0]);
        }

        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    // see LUCENE-4899
    public virtual void TestPhraseHighlightTest()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType type = new FieldType(TextField.TypeStored);
        type.StoreTermVectorOffsets = true;
        type.StoreTermVectorPositions = true;
        type.StoreTermVectors = true;
        type.Freeze();
        Field longTermField = new Field("long_term", "This is a test thisisaverylongwordandmakessurethisfails where foo is highlighted and should be highlighted", type);
        Field noLongTermField = new Field("no_long_term", "This is a test where foo is highlighted and should be highlighted", type);

        doc.Add(longTermField);
        doc.Add(noLongTermField);
        writer.AddDocument(doc);
        FastVectorHighlighter highlighter = new FastVectorHighlighter();
        IndexReader reader = DirectoryReader.Open(writer);
        int docId = 0;
        string field = "no_long_term";
        {
            BooleanQuery.Builder query = new BooleanQuery.Builder();
            query.Add(new TermQuery(new Term(field, "test")), Occur.Must);
            query.Add(new TermQuery(new Term(field, "foo")), Occur.Must);
            query.Add(new TermQuery(new Term(field, "highlighted")), Occur.Must);
            FieldQuery fieldQuery = highlighter.GetFieldQuery(query.Build(), reader);
            string[] bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, field, 18, 1);
            // highlighted results are centered
            AssertEquals(1, bestFragments.Length);
            AssertEquals("<b>foo</b> is <b>highlighted</b>", bestFragments[0]);
        }

        {
            BooleanQuery.Builder query = new BooleanQuery.Builder();
            PhraseQuery pq = new PhraseQuery(5, field, "test", "foo", "highlighted");
            query.Add(new TermQuery(new Term(field, "foo")), Occur.Must);
            query.Add(pq, Occur.Must);
            query.Add(new TermQuery(new Term(field, "highlighted")), Occur.Must);
            FieldQuery fieldQuery = highlighter.GetFieldQuery(query.Build(), reader);
            string[] bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, field, 18, 1);
            // highlighted results are centered
            AssertEquals(1, bestFragments.Length);
            AssertEquals("be <b>highlighted</b>", bestFragments[0]);
            bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, field, 30, 1);
            // highlighted results are centered
            AssertEquals(1, bestFragments.Length);
            AssertEquals("<b>test</b> where <b>foo</b> is <b>highlighted</b> and", bestFragments[0]);
        }

        {
            PhraseQuery query = new PhraseQuery(3, field, "test", "foo", "highlighted");
            FieldQuery fieldQuery = highlighter.GetFieldQuery(query, reader);
            string[] bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, field, 18, 1);
            // highlighted results are centered
            AssertEquals(0, bestFragments.Length);
            bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, field, 30, 1);
            // highlighted results are centered
            AssertEquals(1, bestFragments.Length);
            AssertEquals("<b>test</b> where <b>foo</b> is <b>highlighted</b> and", bestFragments[0]);
        }

        {
            PhraseQuery query = new PhraseQuery(30, field, "test", "foo", "highlighted");
            FieldQuery fieldQuery = highlighter.GetFieldQuery(query, reader);
            string[] bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, field, 18, 1);
            AssertEquals(0, bestFragments.Length);
        }

        {
            BooleanQuery.Builder query = new BooleanQuery.Builder();
            PhraseQuery pq = new PhraseQuery(5, field, "test", "foo", "highlighted");
            BooleanQuery.Builder inner = new BooleanQuery.Builder();
            inner.Add(pq, Occur.Must);
            inner.Add(new TermQuery(new Term(field, "foo")), Occur.Must);
            query.Add(inner.Build(), Occur.Must);
            query.Add(pq, Occur.Must);
            query.Add(new TermQuery(new Term(field, "highlighted")), Occur.Must);
            FieldQuery fieldQuery = highlighter.GetFieldQuery(query.Build(), reader);
            string[] bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, field, 18, 1);
            AssertEquals(1, bestFragments.Length);
            AssertEquals("be <b>highlighted</b>", bestFragments[0]);

            bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, field, 30, 1);
            // highlighted results are centered
            AssertEquals(1, bestFragments.Length);
            AssertEquals("<b>test</b> where <b>foo</b> is <b>highlighted</b> and", bestFragments[0]);
        }

        field = "long_term";
        {
            BooleanQuery.Builder query = new BooleanQuery.Builder();
            query.Add(new TermQuery(new Term(field, "thisisaverylongwordandmakessurethisfails")), Occur.Must);
            query.Add(new TermQuery(new Term(field, "foo")), Occur.Must);
            query.Add(new TermQuery(new Term(field, "highlighted")), Occur.Must);
            FieldQuery fieldQuery = highlighter.GetFieldQuery(query.Build(), reader);
            string[] bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, field, 18, 1);
            // highlighted results are centered
            AssertEquals(1, bestFragments.Length);
            AssertEquals("<b>thisisaverylongwordandmakessurethisfails</b>", bestFragments[0]);
        }

        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestBoostedPhraseHighlightTest()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType type = new FieldType(TextField.TypeStored);
        type.StoreTermVectorOffsets = true;
        type.StoreTermVectorPositions = true;
        type.StoreTermVectors = true;
        type.Freeze();
        StringBuilder text = new StringBuilder();
        text.Append("words words junk junk junk junk junk junk junk junk highlight junk junk junk junk together junk ");
        for (int i = 0; i < 10; i++)
        {
            text.Append("junk junk junk junk junk junk junk junk junk junk junk junk junk junk junk junk junk junk junk junk ");
        }

        text.Append("highlight words together ");
        for (int i = 0; i < 10; i++)
        {
            text.Append("junk junk junk junk junk junk junk junk junk junk junk junk junk junk junk junk junk junk junk junk ");
        }

        doc.Add(new Field("text", text.ToString().Trim(), type));
        writer.AddDocument(doc);
        FastVectorHighlighter highlighter = new FastVectorHighlighter();
        IndexReader reader = DirectoryReader.Open(writer);

        // This mimics what some query parsers do to <highlight words together>
        BooleanQuery.Builder terms = new BooleanQuery.Builder();
        terms.Add(Clause("text", "highlight"), Occur.Must);
        terms.Add(Clause("text", "words"), Occur.Must);
        terms.Add(Clause("text", "together"), Occur.Must);
        // This mimics what some query parsers do to <"highlight words together">
        BooleanQuery.Builder phraseB = new BooleanQuery.Builder();
        phraseB.Add(Clause("text", "highlight", "words", "together"), Occur.Must);
        Query phrase = phraseB.Build();
        phrase = new BoostQuery(phrase, 100F);
        // Now combine those results in a boolean query which should pull the phrases to the front of
        // the list of fragments
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(phrase, Occur.Must);
        query.Add(phrase, Occur.Should);
        FieldQuery fieldQuery = new FieldQuery(query.Build(), reader, true, false);
        string fragment = highlighter.GetBestFragment(fieldQuery, reader, 0, "text", 100);
        AssertEquals("junk junk junk junk junk junk junk junk <b>highlight words together</b> junk junk junk junk junk junk junk junk", fragment);

        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestCommonTermsQueryHighlight()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Simple, true, MockTokenFilter.EnglishStopset));
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter writer = new IndexWriter(dir, iwc); // don't reorder doc ids
        FieldType type = new FieldType(TextField.TypeStored);
        type.StoreTermVectorOffsets = true;
        type.StoreTermVectorPositions = true;
        type.StoreTermVectors = true;
        type.Freeze();
        string[] texts = new string[] { "Hello this is a piece of text that is very long and contains too much preamble and the meat is really here which says kennedy has been shot", "This piece of text refers to Kennedy at the beginning then has a longer piece of text that is very long in the middle and finally ends with another reference to Kennedy", "JFK has been shot", "John Kennedy has been shot", "This text has a typo in referring to Keneddy", "wordx wordy wordz wordx wordy wordx worda wordb wordy wordc", "y z x y z a b", "lets is a the lets is a the lets is a the lets" };
        for (int i = 0; i < texts.Length; i++)
        {
            Document doc = new Document();
            Field field = new Field("field", texts[i], type);
            doc.Add(field);
            writer.AddDocument(doc);
        }

        CommonTermsQuery query = new CommonTermsQuery(Occur.Must, Occur.Should, 2);
        query.Add(new Term("field", "text"));
        query.Add(new Term("field", "long"));
        query.Add(new Term("field", "very"));

        FastVectorHighlighter highlighter = new FastVectorHighlighter();
        IndexReader reader = DirectoryReader.Open(writer);
        IndexSearcher searcher = NewSearcher(reader);
        TopDocs hits = searcher.Search(query, 10);
        AssertEquals(2, hits.TotalHits.Value);
        FieldQuery fieldQuery = highlighter.GetFieldQuery(query, reader);
        string[] bestFragments = highlighter.GetBestFragments(fieldQuery, reader, 1, "field", 1000, 1);
        AssertEquals("This piece of <b>text</b> refers to Kennedy at the beginning then has a longer piece of <b>text</b> that is <b>very</b> <b>long</b> in the middle and finally ends with another reference to Kennedy", bestFragments[0]);

        fieldQuery = highlighter.GetFieldQuery(query, reader);
        bestFragments = highlighter.GetBestFragments(fieldQuery, reader, 0, "field", 1000, 1);
        AssertEquals("Hello this is a piece of <b>text</b> that is <b>very</b> <b>long</b> and contains too much preamble and the meat is really here which says kennedy has been shot", bestFragments[0]);

        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestMatchedFields()
    {
        // Searching just on the stored field doesn't highlight a stopword
        MatchedFieldsTestCase(false, true, "a match", "a <b>match</b>", Clause("field", "a"), Clause("field", "match"));

        // Even if you add an unqueried matched field that would match it
        MatchedFieldsTestCase("a match", "a <b>match</b>", Clause("field", "a"), Clause("field", "match"));

        // Nor if you query the field but don't add it as a matched field to the highlighter
        MatchedFieldsTestCase(false, false, "a match", "a <b>match</b>", Clause("field_exact", "a"), Clause("field", "match"));

        // But if you query the field and add it as a matched field to the highlighter then it is
        // highlighted
        MatchedFieldsTestCase("a match", "<b>a</b> <b>match</b>", Clause("field_exact", "a"), Clause("field", "match"));

        // It is also ok to match just the matched field but get highlighting from the stored field
        MatchedFieldsTestCase("a match", "<b>a</b> <b>match</b>", Clause("field_exact", "a"), Clause("field_exact", "match"));

        // Boosted matched fields work too
        MatchedFieldsTestCase("a match", "<b>a</b> <b>match</b>", Clause("field_exact", 5, "a"), Clause("field", "match"));

        // It is also ok if both the stored and the matched field match the term
        MatchedFieldsTestCase("a match", "a <b>match</b>", Clause("field_exact", "match"), Clause("field", "match"));

        // And the highlighter respects the boosts on matched fields when sorting fragments
        MatchedFieldsTestCase("cat cat junk junk junk junk junk junk junk a cat junk junk", "junk junk <b>a cat</b> junk junk", Clause("field", "cat"), Clause("field_exact", 5, "a", "cat"));
        MatchedFieldsTestCase("cat cat junk junk junk junk junk junk junk a cat junk junk", "<b>cat</b> <b>cat</b> junk junk junk junk", Clause("field", "cat"), Clause("field_exact", "a", "cat"));

        // The same thing works across three fields as well
        MatchedFieldsTestCase("cat cat CAT junk junk junk junk junk junk junk a cat junk junk", "junk junk <b>a cat</b> junk junk", Clause("field", "cat"), Clause("field_exact", 200, "a", "cat"), Clause("field_super_exact", 5, "CAT"));
        MatchedFieldsTestCase("a cat cat junk junk junk junk junk junk junk a CAT junk junk", "junk junk <b>a CAT</b> junk junk", Clause("field", "cat"), Clause("field_exact", 5, "a", "cat"), Clause("field_super_exact", 200, "a", "CAT"));

        // And across fields with different tokenizers!
        MatchedFieldsTestCase("cat cat junk junk junk junk junk junk junk a cat junk junk", "junk junk <b>a cat</b> junk junk", Clause("field_exact", 5, "a", "cat"), Clause("field_characters", "c"));
        MatchedFieldsTestCase("cat cat junk junk junk junk junk junk junk a cat junk junk", "<b>c</b>at <b>c</b>at junk junk junk junk", Clause("field_exact", "a", "cat"), Clause("field_characters", "c"));
        MatchedFieldsTestCase("cat cat junk junk junk junk junk junk junk a cat junk junk", "ca<b>t</b> ca<b>t</b> junk junk junk junk", Clause("field_exact", "a", "cat"), Clause("field_characters", "t"));
        MatchedFieldsTestCase("cat cat junk junk junk junk junk junk junk a cat junk junk", "<b>cat</b> <b>cat</b> junk junk junk junk", /* See how the phrases are joined? */ Clause("field", "cat"), Clause("field_characters", 5, "c"));
        MatchedFieldsTestCase("cat cat junk junk junk junk junk junk junk a cat junk junk", "junk junk <b>a cat</b> junk junk", Clause("field", "cat"), Clause("field_characters", 5, "a", " ", "c", "a", "t"));

        // Phrases and tokens inside one another are joined
        MatchedFieldsTestCase("cats wow", "<b>cats w</b>ow", Clause("field", "cats"), Clause("field_triples", "s w"));

        // Everything works pretty well even if you don't require a field match
        MatchedFieldsTestCase(true, false, "cat cat junk junk junk junk junk junk junk a cat junk junk", "junk junk <b>a cat</b> junk junk", Clause("field", "cat"), Clause("field_characters", 10, "a", " ", "c", "a", "t"));

        // Even boosts keep themselves pretty much intact
        MatchedFieldsTestCase(true, false, "a cat cat junk junk junk junk junk junk junk a CAT junk junk", "junk junk <b>a CAT</b> junk junk", Clause("field", "cat"), Clause("field_exact", 5, "a", "cat"), Clause("field_super_exact", 200, "a", "CAT"));
        MatchedFieldsTestCase(true, false, "cat cat CAT junk junk junk junk junk junk junk a cat junk junk", "junk junk <b>a cat</b> junk junk", Clause("field", "cat"), Clause("field_exact", 200, "a", "cat"), Clause("field_super_exact", 5, "CAT"));

        // Except that all the matched field matches apply even if they aren't mentioned in the query
        // which can make for some confusing scoring.  This isn't too big a deal, just something you
        // need to think about when you don't force a field match.
        MatchedFieldsTestCase(true, false, "cat cat junk junk junk junk junk junk junk a cat junk junk", "<b>cat</b> <b>cat</b> junk junk junk junk", Clause("field", "cat"), Clause("field_characters", 4, "a", " ", "c", "a", "t"));

        // It is also cool to match fields that don't have _exactly_ the same text so long as you are
        // careful.
        // In this case field_sliced is a prefix of field.
        MatchedFieldsTestCase("cat cat junk junk junk junk junk junk junk a cat junk junk", "<b>cat</b> <b>cat</b> junk junk junk junk", Clause("field_sliced", "cat"));

        // Multiple matches add to the score of the segment
        MatchedFieldsTestCase("cat cat junk junk junk junk junk junk junk a cat junk junk", "<b>cat</b> <b>cat</b> junk junk junk junk", Clause("field", "cat"), Clause("field_sliced", "cat"), Clause("field_exact", 2, "a", "cat"));
        MatchedFieldsTestCase("cat cat junk junk junk junk junk junk junk a cat junk junk", "junk junk <b>a cat</b> junk junk", Clause("field", "cat"), Clause("field_sliced", "cat"), Clause("field_exact", 4, "a", "cat"));

        // Even fields with tokens on top of one another are ok
        MatchedFieldsTestCase("cat cat junk junk junk junk junk junk junk a cat junk junk", "<b>cat</b> cat junk junk junk junk", Clause("field_der_red", 2, "der"), Clause("field_exact", "a", "cat"));
        MatchedFieldsTestCase("cat cat junk junk junk junk junk junk junk a cat junk junk", "<b>cat</b> cat junk junk junk junk", Clause("field_der_red", 2, "red"), Clause("field_exact", "a", "cat"));
        MatchedFieldsTestCase("cat cat junk junk junk junk junk junk junk a cat junk junk", "<b>cat</b> cat junk junk junk junk", Clause("field_der_red", "red"), Clause("field_der_red", "der"), Clause("field_exact", "a", "cat"));
    }

    public virtual void TestMultiValuedSortByScore()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType type = new FieldType(TextField.TypeStored);
        type.StoreTermVectorOffsets = true;
        type.StoreTermVectorPositions = true;
        type.StoreTermVectors = true;
        type.Freeze();
        doc.Add(new Field("field", "zero if naught", type)); // The first two fields contain the best match
        doc.Add(new Field("field", "hero of legend", type)); // but total a lower score (3) than the bottom
        doc.Add(new Field("field", "naught of hero", type)); // two fields (4)
        doc.Add(new Field("field", "naught of hero", type));
        writer.AddDocument(doc);

        FastVectorHighlighter highlighter = new FastVectorHighlighter();

        ScoreOrderFragmentsBuilder fragmentsBuilder = new ScoreOrderFragmentsBuilder();
        fragmentsBuilder.IsDiscreteMultiValueHighlighting = true;
        IndexReader reader = DirectoryReader.Open(writer);
        string[] preTags = new string[] { "<b>" };
        string[] postTags = new string[] { "</b>" };
        IEncoder encoder = new DefaultEncoder();
        int docId = 0;
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(Clause("field", "hero"), Occur.Should);
        query.Add(Clause("field", "of"), Occur.Should);
        query.Add(Clause("field", "legend"), Occur.Should);
        FieldQuery fieldQuery = highlighter.GetFieldQuery(query.Build(), reader);

        foreach (IFragListBuilder fragListBuilder in new IFragListBuilder[] { new SimpleFragListBuilder(), new WeightedFragListBuilder() })
        {
            string[] bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 20, 1, fragListBuilder, fragmentsBuilder, preTags, postTags, encoder);
            AssertEquals("<b>hero</b> <b>of</b> <b>legend</b>", bestFragments[0]);
            bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 28, 1, fragListBuilder, fragmentsBuilder, preTags, postTags, encoder);
            AssertEquals("<b>hero</b> <b>of</b> <b>legend</b>", bestFragments[0]);
            bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 30000, 1, fragListBuilder, fragmentsBuilder, preTags, postTags, encoder);
            AssertEquals("<b>hero</b> <b>of</b> <b>legend</b>", bestFragments[0]);
        }

        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestWithSynonym()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        FieldType type = new FieldType(TextField.TypeStored);
        type.StoreTermVectorOffsets = true;
        type.StoreTermVectorPositions = true;
        type.StoreTermVectors = true;
        type.Freeze();

        Document doc = new Document();
        doc.Add(new Field("field", "the quick brown fox", type));
        writer.AddDocument(doc);
        FastVectorHighlighter highlighter = new FastVectorHighlighter();

        IndexReader reader = DirectoryReader.Open(writer);
        int docId = 0;

        // query1: simple synonym query
        SynonymQuery synQuery = new SynonymQuery.Builder("field").AddTerm(new Term("field", "quick")).AddTerm(new Term("field", "fast")).Build();
        FieldQuery fieldQuery = highlighter.GetFieldQuery(synQuery, reader);
        string[] bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 54, 1);
        AssertEquals("the <b>quick</b> brown fox", bestFragments[0]);

        // query2: boolean query with synonym query
        BooleanQuery.Builder bq = new BooleanQuery.Builder().Add(new BooleanClause(synQuery, Occur.Must)).Add(new BooleanClause(new TermQuery(new Term("field", "fox")), Occur.Must));
        fieldQuery = highlighter.GetFieldQuery(bq.Build(), reader);
        bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 54, 1);
        AssertEquals("the <b>quick</b> brown <b>fox</b>", bestFragments[0]);

        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestBooleanPhraseWithSynonym()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType type = new FieldType(TextField.TypeNotStored);
        type.StoreTermVectorOffsets = true;
        type.StoreTermVectorPositions = true;
        type.StoreTermVectors = true;
        type.Freeze();
        Token syn = new Token("httpwwwfacebookcom", 6, 29);
        syn.PositionIncrement = 0;
        CannedTokenStream ts = new CannedTokenStream(new Token("test", 0, 4), new Token("http", 6, 10), syn, new Token("www", 13, 16), new Token("facebook", 17, 25), new Token("com", 26, 29));
        Field field = new Field("field", ts, type);
        doc.Add(field);
        doc.Add(new StoredField("field", "Test: http://www.facebook.com"));
        writer.AddDocument(doc);
        FastVectorHighlighter highlighter = new FastVectorHighlighter();

        IndexReader reader = DirectoryReader.Open(writer);
        int docId = 0;

        // query1: match
        PhraseQuery pq = new PhraseQuery("field", "test", "http", "www", "facebook", "com");
        FieldQuery fieldQuery = highlighter.GetFieldQuery(pq, reader);
        string[] bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 54, 1);
        AssertEquals("<b>Test: http://www.facebook.com</b>", bestFragments[0]);

        // query2: match
        PhraseQuery pq2 = new PhraseQuery("field", "test", "httpwwwfacebookcom", "www", "facebook", "com");
        fieldQuery = highlighter.GetFieldQuery(pq2, reader);
        bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 54, 1);
        AssertEquals("<b>Test: http://www.facebook.com</b>", bestFragments[0]);

        // query3: OR query1 and query2 together
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(pq, Occur.Should);
        bq.Add(pq2, Occur.Should);
        fieldQuery = highlighter.GetFieldQuery(bq.Build(), reader);
        bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 54, 1);
        AssertEquals("<b>Test: http://www.facebook.com</b>", bestFragments[0]);

        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestPhrasesSpanningFieldValues()
    {
        Directory dir = NewDirectory();
        // positionIncrementGap is 0 so the phrase is found across multiple field
        // values.
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        FieldType type = new FieldType(TextField.TypeStored);
        type.StoreTermVectorOffsets = true;
        type.StoreTermVectorPositions = true;
        type.StoreTermVectors = true;
        type.Freeze();

        Document doc = new Document();
        doc.Add(new Field("field", "one two three five", type));
        doc.Add(new Field("field", "two three four", type));
        doc.Add(new Field("field", "five six five", type));
        doc.Add(new Field("field", "six seven eight nine eight nine eight " + "nine eight nine eight nine eight nine", type));
        doc.Add(new Field("field", "eight nine", type));
        doc.Add(new Field("field", "ten eleven", type));
        doc.Add(new Field("field", "twelve thirteen", type));
        writer.AddDocument(doc);

        BaseFragListBuilder fragListBuilder = new SimpleFragListBuilder();
        BaseFragmentsBuilder fragmentsBuilder = new SimpleFragmentsBuilder();
        fragmentsBuilder.IsDiscreteMultiValueHighlighting = true;
        FastVectorHighlighter highlighter = new FastVectorHighlighter(true, true, fragListBuilder, fragmentsBuilder);
        IndexReader reader = DirectoryReader.Open(writer);
        int docId = 0;

        // Phrase that spans a field value
        Query q = new PhraseQuery("field", "four", "five");
        FieldQuery fieldQuery = highlighter.GetFieldQuery(q, reader);
        string[] bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 1000, 1000);
        AssertEquals("two three <b>four</b>", bestFragments[0]);
        AssertEquals("<b>five</b> six five", bestFragments[1]);
        AssertEquals(2, bestFragments.Length);

        // Phrase that ends at a field value
        q = new PhraseQuery("field", "three", "five");
        fieldQuery = highlighter.GetFieldQuery(q, reader);
        bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 1000, 1000);
        AssertEquals("one two <b>three five</b>", bestFragments[0]);
        AssertEquals(1, bestFragments.Length);

        // Phrase that spans across three values
        q = new PhraseQuery("field", "nine", "ten", "eleven", "twelve");
        fieldQuery = highlighter.GetFieldQuery(q, reader);
        bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 1000, 1000);
        AssertEquals("eight <b>nine</b>", bestFragments[0]);
        AssertEquals("<b>ten eleven</b>", bestFragments[1]);
        AssertEquals("<b>twelve</b> thirteen", bestFragments[2]);
        AssertEquals(3, bestFragments.Length);

        // Term query that appears in multiple values
        q = new TermQuery(new Term("field", "two"));
        fieldQuery = highlighter.GetFieldQuery(q, reader);
        bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 1000, 1000);
        AssertEquals("one <b>two</b> three five", bestFragments[0]);
        AssertEquals("<b>two</b> three four", bestFragments[1]);
        AssertEquals(2, bestFragments.Length);

        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    private void MatchedFieldsTestCase(string fieldValue, string expected, params Query[] queryClauses)
    {
        MatchedFieldsTestCase(true, true, fieldValue, expected, queryClauses);
    }

    private void MatchedFieldsTestCase(bool useMatchedFields, bool fieldMatch, string fieldValue, string expected, params Query[] queryClauses)
    {
        Document doc = new Document();
        FieldType stored = new FieldType(TextField.TypeStored);
        stored.StoreTermVectorOffsets = true;
        stored.StoreTermVectorPositions = true;
        stored.StoreTermVectors = true;
        stored.Freeze();
        FieldType matched = new FieldType(TextField.TypeNotStored);
        matched.StoreTermVectorOffsets = true;
        matched.StoreTermVectorPositions = true;
        matched.StoreTermVectors = true;
        matched.Freeze();
        doc.Add(new Field("field", fieldValue, stored)); // Whitespace tokenized with English stop words
        doc.Add(new Field("field_exact", fieldValue, matched)); // Whitespace tokenized without stop words
        doc.Add(new Field("field_super_exact", fieldValue, matched)); // Whitespace tokenized without toLower
        doc.Add(new Field("field_characters", fieldValue, matched)); // Each letter is a token
        doc.Add(new Field("field_triples", fieldValue, matched)); // Every three letters is a token
        doc.Add(new Field("field_sliced", fieldValue.SubstringFromTo(0, /* Sliced at 10 chars then analyzed just like field */ Math.Min(fieldValue.Length - 1, 10)), matched));
        doc.Add(new Field("field_der_red", new CannedTokenStream( /* Hacky field containing "der" and "red" at pos = 0 */ Token("der", 1, 0, 3), Token("red", 0, 0, 3)), matched));
        Dictionary<string, Analyzer> fieldAnalyzers = new Dictionary<string, Analyzer>();
        fieldAnalyzers.Put("field", new MockAnalyzer(Random(), MockTokenizer.Whitespace, true, MockTokenFilter.EnglishStopset));
        fieldAnalyzers.Put("field_exact", new MockAnalyzer(Random()));
        fieldAnalyzers.Put("field_super_exact", new MockAnalyzer(Random(), MockTokenizer.Whitespace, false));
        fieldAnalyzers.Put("field_characters", new MockAnalyzer(Random(), new CharacterRunAutomaton(new RegExp(".").ToAutomaton()), true));
        fieldAnalyzers.Put("field_triples", new MockAnalyzer(Random(), new CharacterRunAutomaton(new RegExp("...").ToAutomaton()), true));
        fieldAnalyzers.Put("field_sliced", fieldAnalyzers.GetValueOrDefault("field"));
        fieldAnalyzers.Put("field_der_red", fieldAnalyzers.GetValueOrDefault("field")); // This is required even though we provide a token stream
        Analyzer analyzer = new AnonymousDelegatingAnalyzerWrapper(fieldAnalyzers);

        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(analyzer));
        writer.AddDocument(doc);

        FastVectorHighlighter highlighter = new FastVectorHighlighter();
        IFragListBuilder fragListBuilder = new SimpleFragListBuilder();
        IFragmentsBuilder fragmentsBuilder = new ScoreOrderFragmentsBuilder();
        IndexReader reader = DirectoryReader.Open(writer);
        string[] preTags = new string[] { "<b>" };
        string[] postTags = new string[] { "</b>" };
        IEncoder encoder = new DefaultEncoder();
        int docId = 0;
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        foreach (Query clause in queryClauses)
        {
            query.Add(clause, Occur.Must);
        }

        FieldQuery fieldQuery = new FieldQuery(query.Build(), reader, true, fieldMatch);
        string[] bestFragments;
        if (useMatchedFields)
        {
            HashSet<string> matchedFields = new HashSet<string>();
            matchedFields.Add("field");
            matchedFields.Add("field_exact");
            matchedFields.Add("field_super_exact");
            matchedFields.Add("field_characters");
            matchedFields.Add("field_triples");
            matchedFields.Add("field_sliced");
            matchedFields.Add("field_der_red");
            bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", matchedFields, 25, 1, fragListBuilder, fragmentsBuilder, preTags, postTags, encoder);
        }
        else
        {
            bestFragments = highlighter.GetBestFragments(fieldQuery, reader, docId, "field", 25, 1, fragListBuilder, fragmentsBuilder, preTags, postTags, encoder);
        }

        AssertEquals(expected, bestFragments[0]);

        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousDelegatingAnalyzerWrapper(Dictionary<string, Analyzer> fieldAnalyzers) : DelegatingAnalyzerWrapper(Analyzer.PerFieldReuseStrategy)
    {
        protected override Analyzer GetWrappedAnalyzer(string fieldName)
        {
            return fieldAnalyzers.GetValueOrDefault(fieldName);
        }
    }

    private Query Clause(string field, params string[] terms)
    {
        return Clause(field, 1, terms);
    }

    private Query Clause(string field, float boost, params string[] terms)
    {
        Query q;
        if (terms.Length == 1)
        {
            q = new TermQuery(new Term(field, terms[0]));
        }
        else
        {
            q = new PhraseQuery(field, terms);
        }

        q = new BoostQuery(q, boost);
        return q;
    }

    private static Token Token(string term, int posInc, int startOffset, int endOffset)
    {
        Token t = new Token(term, startOffset, endOffset);
        t.PositionIncrement = posInc;
        return t;
    }
}
