using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search;

public class TestAutomatonQueryUnicode : LuceneTestCase
{
    private IndexReader reader;
    private IndexSearcher searcher;
    private Directory directory;
    private static readonly string Fn = "field";
    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        Document doc = new Document();
        Field titleField = NewTextField("title", "some title", Field.Store.No);
        Field field = NewTextField(Fn, "", Field.Store.No);
        Field footerField = NewTextField("footer", "a footer", Field.Store.No);
        doc.Add(titleField);
        doc.Add(field);
        doc.Add(footerField);
        field.SetStringValue("𩬅abcdef");
        writer.AddDocument(doc);
        field.SetStringValue("𩬆ghijkl");
        writer.AddDocument(doc);
        // this sorts before the previous two in UTF-8/UTF-32, but after in UTF-16!!!
        field.SetStringValue("ﮔmnopqr");
        writer.AddDocument(doc);
        // this one too.
        field.SetStringValue("ﮕstuvwx");
        writer.AddDocument(doc);
        field.SetStringValue("a￼bc");
        writer.AddDocument(doc);
        field.SetStringValue("a�bc");
        writer.AddDocument(doc);
        field.SetStringValue("a\ufffebc");
        writer.AddDocument(doc);
        field.SetStringValue("aﮔbc");
        writer.AddDocument(doc);
        field.SetStringValue("bacadaba");
        writer.AddDocument(doc);
        field.SetStringValue("�");
        writer.AddDocument(doc);
        field.SetStringValue("�𩬅");
        writer.AddDocument(doc);
        field.SetStringValue("��");
        writer.AddDocument(doc);
        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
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

    private long AutomatonQueryNrHits(AutomatonQuery query)
    {
        return searcher.Search(query, 5).TotalHits.Value;
    }

    private void AssertAutomatonHits(int expected, Automaton automaton)
    {
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.ScoringBooleanRewrite)));
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.ConstantScoreRewrite)));
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.ConstantScoreBlendedRewrite)));
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.ConstantScoreBooleanRewrite)));
    }

    /// <summary>
    /// Test that AutomatonQuery interacts with lucene's sort order correctly.
    ///
    /// <p>This expression matches something either starting with the arabic presentation forms block,
    /// or a supplementary character.
    /// </summary>
    public virtual void TestSortOrder()
    {
        Automaton a = new RegExp("((𩬅)|ﮔ).*").ToAutomaton();
        AssertAutomatonHits(2, a);
    }
}
