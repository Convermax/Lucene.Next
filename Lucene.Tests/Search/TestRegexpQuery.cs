using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util.Automaton;
using static Lucene.Tests.Util.TestUtil;

namespace Lucene.Search;

public class TestRegexpQuery : LuceneTestCase
{
    private IndexSearcher searcher;
    private IndexReader reader;
    private Directory directory;
    private static readonly string Fn = "field";
    public TestRegexpQuery()
    {
        base.SetUp();
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        Document doc = new Document();
        doc.Add(NewTextField(Fn, "the quick brown fox jumps over the lazy ??? dog 493432 49344 [foo] 12.3 \\ ς", Field.Store.No));
        writer.AddDocument(doc);
        reader = writer.GetReader();
        writer.Dispose();
        searcher = NewSearcher(reader);
    }

    public override void Dispose()
    {
        reader.Dispose();
        directory.Dispose();
        base.Dispose();
    }

    private Term NewTerm(string value)
    {
        return new Term(Fn, value);
    }

    private long RegexQueryNrHits(string regex)
    {
        RegexpQuery query = new RegexpQuery(NewTerm(regex));
        return searcher.Count(query);
    }

    private long CaseInsensitiveRegexQueryNrHits(string regex)
    {
        RegexpQuery query = new RegexpQuery(NewTerm(regex), RegExp.All, RegExp.CaseInsensitive, RegexpQuery.DefaultProvider, MultiTermQuery.ConstantScoreBlendedRewrite);
        return searcher.Count(query);
    }

    public virtual void TestRegex1()
    {
        AssertEquals(1, RegexQueryNrHits("q.[aeiou]c.*"));
    }

    public virtual void TestRegex2()
    {
        AssertEquals(0, RegexQueryNrHits(".[aeiou]c.*"));
    }

    public virtual void TestRegex3()
    {
        AssertEquals(0, RegexQueryNrHits("q.[aeiou]c"));
    }

    // Match-all-suffix optimization does not support RegexpQuery yet; only check the correctness.
    public virtual void TestSubBlock()
    {
        Directory dir = NewDirectory();
        // Set minTermBlockSize to 2, maxTermBlockSize to 3, to generate subBlock.
        PostingsFormat postingsFormat = GetDefaultPostingsFormat(2, 3);

        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.Codec = AlwaysPostingsFormat(postingsFormat);
        IndexWriter writer = new IndexWriter(dir, iwc);
        string[] categories = new string[] { "regular", "request", "rest", "teacher", "team" };

        foreach (string category in categories)
        {
            Document doc = new Document();
            doc.Add(NewStringField("category", category, Field.Store.Yes));
            writer.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(writer);
        Query query = new RegexpQuery(new Term("category", "re.*"));

        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals(3, hits.Length);

        query = new RegexpQuery(new Term("category", "tea.*"));
        searcher = NewSearcher(reader);
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals(2, hits.Length);

        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    // Match-all-suffix optimization does not support RegexpQuery yet; only check the correctness.
    public virtual void TestDeepSubBlock()
    {
        Directory dir = NewDirectory();
        // Set minTermBlockSize to 2, maxTermBlockSize to 3, to generate deep subBlock.
        PostingsFormat postingsFormat = GetDefaultPostingsFormat(2, 3);

        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.Codec = AlwaysPostingsFormat(postingsFormat);
        IndexWriter writer = new IndexWriter(dir, iwc);
        string[] categories = new string[] { "regular", "request1", "request2", "request3", "request4", "rest", "teacher", "team" };

        foreach (string category in categories)
        {
            Document doc = new Document();
            doc.Add(NewStringField("category", category, Field.Store.Yes));
            writer.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(writer);
        Query query = new RegexpQuery(new Term("category", "re.*"));
        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals(6, hits.Length);

        query = new RegexpQuery(new Term("category", "tea.*"));
        searcher = NewSearcher(reader);
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals(2, hits.Length);

        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestNumericRange()
    {
        AssertEquals(1, RegexQueryNrHits("<420000-600000>"));
        AssertEquals(0, RegexQueryNrHits("<493433-600000>"));
    }

    public virtual void TestCharacterClasses()
    {
        AssertEquals(0, RegexQueryNrHits("\\d"));
        AssertEquals(1, RegexQueryNrHits("\\d*"));
        AssertEquals(1, RegexQueryNrHits("\\d{6}"));
        AssertEquals(1, RegexQueryNrHits("[a\\d]{6}"));
        AssertEquals(1, RegexQueryNrHits("\\d{2,7}"));
        AssertEquals(0, RegexQueryNrHits("\\d{4}"));
        AssertEquals(0, RegexQueryNrHits("\\dog"));
        AssertEquals(1, RegexQueryNrHits("493\\d32"));
        AssertEquals(1, RegexQueryNrHits("\\wox"));
        AssertEquals(1, RegexQueryNrHits("493\\w32"));
        AssertEquals(1, RegexQueryNrHits("\\?\\?\\?"));
        AssertEquals(1, RegexQueryNrHits("\\?\\W\\?"));
        AssertEquals(1, RegexQueryNrHits("\\?\\S\\?"));
        AssertEquals(1, RegexQueryNrHits("\\[foo\\]"));
        AssertEquals(1, RegexQueryNrHits("\\[\\w{3}\\]"));
        // no matches because all whitespace stripped
        AssertEquals(0, RegexQueryNrHits("\\s.*"));
        // matches quick
        AssertEquals(1, RegexQueryNrHits("\\S*ck"));
        // matches 12.3
        AssertEquals(1, RegexQueryNrHits("[\\d\\.]{3,10}"));
        // matches 12.3
        AssertEquals(1, RegexQueryNrHits("\\d{1,3}(\\.(\\d{1,2}))+"));
        AssertEquals(1, RegexQueryNrHits("\\\\"));
        AssertEquals(1, RegexQueryNrHits("\\\\.*"));
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            RegexQueryNrHits("\\p");
        });
        AssertTrue(expected.GetMessage().Contains("invalid character class"));
    }

    public virtual void TestCaseInsensitive()
    {
        AssertEquals(0, RegexQueryNrHits("Quick"));
        AssertEquals(1, CaseInsensitiveRegexQueryNrHits("Quick"));
        AssertEquals(1, CaseInsensitiveRegexQueryNrHits("Σ"));
        AssertEquals(1, CaseInsensitiveRegexQueryNrHits("σ"));
    }

    public virtual void TestRegexNegatedCharacterClass()
    {
        AssertEquals(1, RegexQueryNrHits("[^a-z]"));
        AssertEquals(1, RegexQueryNrHits("[^03ad]"));
    }

    public virtual void TestCustomProvider()
    {
        AutomatonProvider myProvider = new AnonymousAutomatonProvider().GetAutomaton;
        RegexpQuery query = new RegexpQuery(NewTerm("<quickBrown>"), RegExp.All, 0, myProvider, MultiTermQuery.ConstantScoreBlendedRewrite);
        AssertEquals(1, searcher.Search(query, 5).TotalHits.Value);
    }

    private sealed class AnonymousAutomatonProvider
    {
        // automaton that matches quick or brown
        private Automaton quickBrownAutomaton = Operations.Union(Arrays.AsList(Automata.MakeString("quick"), Automata.MakeString("brown"), Automata.MakeString("bob")));
        public Automaton GetAutomaton(string name)
        {
            if (name.Equals("quickBrown"))
                return quickBrownAutomaton;
            else
                return null;
        }
    }

    /// <summary>
    /// Test a corner case for backtracking: In this case the term dictionary has 493432 followed by
    /// 49344. When backtracking from 49343... to 4934, it's necessary to test that 4934 itself is ok
    /// before trying to append more characters.
    /// </summary>
    public virtual void TestBacktracking()
    {
        AssertEquals(1, RegexQueryNrHits("4934[314]"));
    }
}
