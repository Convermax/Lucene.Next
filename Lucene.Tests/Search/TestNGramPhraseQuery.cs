using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestNGramPhraseQuery : LuceneTestCase
{
    private static IndexReader reader;
    private static Lucene.Store.Directory directory;
    private static IndexSearcher searcher;
    public TestNGramPhraseQuery()
    {
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        writer.Dispose();
        reader = DirectoryReader.Open(directory);
        searcher = new IndexSearcher(reader);
    }

    public override void Dispose()
    {
        base.Dispose();
        reader.Dispose();
        reader = null;
        directory.Dispose();
        directory = null;
    }

    public virtual void TestRewrite()
    {
        // bi-gram test ABC => AB/BC => AB/BC
        NGramPhraseQuery pq1 = new NGramPhraseQuery(2, new PhraseQuery("f", "AB", "BC"));
        Query q = pq1.Rewrite(searcher);
        AssertSame(q.Rewrite(searcher), q);
        PhraseQuery rewritten1 = (PhraseQuery)(q);
        AssertArrayEquals(new Term[] { new Term("f", "AB"), new Term("f", "BC") }, rewritten1.GetTerms());
        AssertArrayEquals(new int[] { 0, 1 }, rewritten1.GetPositions());
        // bi-gram test ABCD => AB/BC/CD => AB//CD
        NGramPhraseQuery pq2 = new NGramPhraseQuery(2, new PhraseQuery("f", "AB", "BC", "CD"));
        q = pq2.Rewrite(searcher);
        AssertTrue(q is PhraseQuery);
        AssertNotSame(pq2, q);
        PhraseQuery rewritten2 = (PhraseQuery)(q);
        AssertArrayEquals(new Term[] { new Term("f", "AB"), new Term("f", "CD") }, rewritten2.GetTerms());
        AssertArrayEquals(new int[] { 0, 2 }, rewritten2.GetPositions());
        // tri-gram test ABCDEFGH => ABC/BCD/CDE/DEF/EFG/FGH => ABC///DEF//FGH
        NGramPhraseQuery pq3 = new NGramPhraseQuery(3, new PhraseQuery("f", "ABC", "BCD", "CDE", "DEF", "EFG", "FGH"));
        q = pq3.Rewrite(searcher);
        AssertTrue(q is PhraseQuery);
        AssertNotSame(pq3, q);
        PhraseQuery rewritten3 = (PhraseQuery)(q);
        AssertArrayEquals(new Term[] { new Term("f", "ABC"), new Term("f", "DEF"), new Term("f", "FGH") }, rewritten3.GetTerms());
        AssertArrayEquals(new int[] { 0, 3, 5 }, rewritten3.GetPositions());
    }
}
