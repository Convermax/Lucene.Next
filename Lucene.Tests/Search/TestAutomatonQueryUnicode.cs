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
    private Lucene.Store.Directory directory;
    private static readonly string FN = "field";
    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        Lucene.Documents.Field titleField = NewTextField("title", "some title", Field.Store.NO);
        Lucene.Documents.Field field = NewTextField(FN, "", Field.Store.NO);
        Lucene.Documents.Field footerField = NewTextField("footer", "a footer", Field.Store.NO);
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
        return new Term(FN, value);
    }

    private long AutomatonQueryNrHits(AutomatonQuery query)
    {
        return searcher.Search(query, 5).totalHits.value;
    }

    private void AssertAutomatonHits(int expected, Lucene.Util.Automaton.Automaton automaton)
    {
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.SCORING_BOOLEAN_REWRITE)));
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.CONSTANT_SCORE_REWRITE)));
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE)));
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.CONSTANT_SCORE_BOOLEAN_REWRITE)));
    }

    /// <summary>
    /// Test that AutomatonQuery interacts with lucene's sort order correctly.
    ///
    /// <p>This expression matches something either starting with the arabic presentation forms block,
    /// or a supplementary character.
    /// </summary>
    public virtual void TestSortOrder()
    {
        Lucene.Util.Automaton.Automaton a = new RegExp("((𩬅)|ﮔ).*").ToAutomaton();
        AssertAutomatonHits(2, a);
    }
}
