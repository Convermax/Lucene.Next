using Lucene.Tests.Util;
using TermInfo = Lucene.Search.VectorHighlight.FieldTermStack.TermInfo;
using Toffs = Lucene.Search.VectorHighlight.FieldPhraseList.WeightedPhraseInfo.Toffs;
using WeightedPhraseInfo = Lucene.Search.VectorHighlight.FieldPhraseList.WeightedPhraseInfo;

namespace Lucene.Search.VectorHighlight;

public class TestFieldPhraseList : AbstractTestCase
{
    public virtual void Test1TermIndex()
    {
        Make1d1fIndex("a");

        FieldQuery fq = new FieldQuery(Tq("a"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(1, fpl.phraseList.Count);
        AssertEquals("a(1.0)((0,1))", fpl.phraseList[0].ToString());

        fq = new FieldQuery(Tq("b"), true, true);
        stack = new FieldTermStack(reader, 0, F, fq);
        fpl = new FieldPhraseList(stack, fq);
        AssertEquals(0, fpl.phraseList.Count);
    }

    public virtual void Test2TermsIndex()
    {
        Make1d1fIndex("a a");

        FieldQuery fq = new FieldQuery(Tq("a"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(2, fpl.phraseList.Count);
        AssertEquals("a(1.0)((0,1))", fpl.phraseList[0].ToString());
        AssertEquals("a(1.0)((2,3))", fpl.phraseList[1].ToString());
    }

    public virtual void Test1PhraseIndex()
    {
        Make1d1fIndex("a b");

        FieldQuery fq = new FieldQuery(PqF("a", "b"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(1, fpl.phraseList.Count);
        AssertEquals("ab(1.0)((0,3))", fpl.phraseList[0].ToString());

        fq = new FieldQuery(Tq("b"), true, true);
        stack = new FieldTermStack(reader, 0, F, fq);
        fpl = new FieldPhraseList(stack, fq);
        AssertEquals(1, fpl.phraseList.Count);
        AssertEquals("b(1.0)((2,3))", fpl.phraseList[0].ToString());
    }

    public virtual void Test1PhraseIndexB()
    {
        // 01 12 23 34 45 56 67 78 (offsets)
        // bb|bb|ba|ac|cb|ba|ab|bc
        //  0  1  2  3  4  5  6  7 (positions)
        Make1d1fIndexB("bbbacbabc");

        FieldQuery fq = new FieldQuery(PqF("ba", "ac"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(1, fpl.phraseList.Count);
        AssertEquals("baac(1.0)((2,5))", fpl.phraseList[0].ToString());
    }

    public virtual void Test2ConcatTermsIndexB()
    {
        // 01 12 23 (offsets)
        // ab|ba|ab
        //  0  1  2 (positions)
        Make1d1fIndexB("abab");

        FieldQuery fq = new FieldQuery(Tq("ab"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(2, fpl.phraseList.Count);
        AssertEquals("ab(1.0)((0,2))", fpl.phraseList[0].ToString());
        AssertEquals("ab(1.0)((2,4))", fpl.phraseList[1].ToString());
    }

    public virtual void Test2Terms1PhraseIndex()
    {
        Make1d1fIndex("c a a b");

        // phraseHighlight = true
        FieldQuery fq = new FieldQuery(PqF("a", "b"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(1, fpl.phraseList.Count);
        AssertEquals("ab(1.0)((4,7))", fpl.phraseList[0].ToString());

        // phraseHighlight = false
        fq = new FieldQuery(PqF("a", "b"), false, true);
        stack = new FieldTermStack(reader, 0, F, fq);
        fpl = new FieldPhraseList(stack, fq);
        AssertEquals(2, fpl.phraseList.Count);
        AssertEquals("a(1.0)((2,3))", fpl.phraseList[0].ToString());
        AssertEquals("ab(1.0)((4,7))", fpl.phraseList[1].ToString());
    }

    public virtual void TestPhraseSlop()
    {
        Make1d1fIndex("c a a b c");

        FieldQuery fq = new FieldQuery(PqF(2F, 1, "a", "c"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(1, fpl.phraseList.Count);
        AssertEquals("ac(2.0)((4,5)(8,9))", fpl.phraseList[0].ToString());
        AssertEquals(4, fpl.phraseList[0].StartOffset);
        AssertEquals(9, fpl.phraseList[0].EndOffset);
    }

    public virtual void Test2PhrasesOverlap()
    {
        Make1d1fIndex("d a b c d");

        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(PqF("a", "b"), Occur.Should);
        query.Add(PqF("b", "c"), Occur.Should);
        FieldQuery fq = new FieldQuery(query.Build(), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(1, fpl.phraseList.Count);
        AssertEquals("abc(1.0)((2,7))", fpl.phraseList[0].ToString());
    }

    public virtual void Test3TermsPhrase()
    {
        Make1d1fIndex("d a b a b c d");

        FieldQuery fq = new FieldQuery(PqF("a", "b", "c"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(1, fpl.phraseList.Count);
        AssertEquals("abc(1.0)((6,11))", fpl.phraseList[0].ToString());
    }

    public virtual void TestSearchLongestPhrase()
    {
        Make1d1fIndex("d a b d c a b c");

        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(PqF("a", "b"), Occur.Should);
        query.Add(PqF("a", "b", "c"), Occur.Should);
        FieldQuery fq = new FieldQuery(query.Build(), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(2, fpl.phraseList.Count);
        AssertEquals("ab(1.0)((2,5))", fpl.phraseList[0].ToString());
        AssertEquals("abc(1.0)((10,15))", fpl.phraseList[1].ToString());
    }

    public virtual void Test1PhraseShortMV()
    {
        MakeIndexShortMV();

        FieldQuery fq = new FieldQuery(Tq("d"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(1, fpl.phraseList.Count);
        AssertEquals("d(1.0)((9,10))", fpl.phraseList[0].ToString());
    }

    public virtual void Test1PhraseLongMV()
    {
        MakeIndexLongMV();

        FieldQuery fq = new FieldQuery(PqF("search", "engines"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(2, fpl.phraseList.Count);
        AssertEquals("searchengines(1.0)((102,116))", fpl.phraseList[0].ToString());
        AssertEquals("searchengines(1.0)((157,171))", fpl.phraseList[1].ToString());
    }

    public virtual void Test1PhraseLongMVB()
    {
        MakeIndexLongMVB();

        FieldQuery fq = new FieldQuery(PqF("sp", "pe", "ee", "ed"), true, true); // "speed" -(2gram)-> "sp","pe","ee","ed"
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(1, fpl.phraseList.Count);
        AssertEquals("sppeeeed(1.0)((88,93))", fpl.phraseList[0].ToString());
    }

    /* This test shows a big speedup from limiting the number of analyzed phrases in
    * this bad case for FieldPhraseList */
    /* But it is not reliable as a unit test since it is timing-dependent
    public void testManyRepeatedTerms() throws Exception {
    long t = System.currentTimeMillis();
    testManyTermsWithLimit (-1);
    long t1 = System.currentTimeMillis();
    testManyTermsWithLimit (1);
    long t2 = System.currentTimeMillis();
    assertTrue (t2-t1 * 1000 < t1-t);
    }
    private void testManyTermsWithLimit (int limit) throws Exception {
    StringBuilder buf = new StringBuilder ();
    for (int i = 0; i < 16000; i++) {
    buf.append("a b c ");
    }
    make1d1fIndex( buf.toString());

    Query query = tq("a");
    FieldQuery fq = new FieldQuery( query, true, true );
    FieldTermStack stack = new FieldTermStack( reader, 0, F, fq );
    FieldPhraseList fpl = new FieldPhraseList( stack, fq, limit);
    if (limit < 0 || limit > 16000)
    assertEquals( 16000, fpl.phraseList.size() );
    else
    assertEquals( limit, fpl.phraseList.size() );
    assertEquals( "a(1.0)((0,1))", fpl.phraseList.get( 0 ).toString() );
    }
    */

    public virtual void TestWeightedPhraseInfoComparisonConsistency()
    {
        WeightedPhraseInfo a = NewInfo(0, 0, 1);
        WeightedPhraseInfo b = NewInfo(1, 2, 1);
        WeightedPhraseInfo c = NewInfo(2, 3, 1);
        WeightedPhraseInfo d = NewInfo(0, 0, 1);
        WeightedPhraseInfo e = NewInfo(0, 0, 2);

        AssertConsistentEquals(a, a);
        AssertConsistentEquals(b, b);
        AssertConsistentEquals(c, c);
        AssertConsistentEquals(d, d);
        AssertConsistentEquals(e, e);
        AssertConsistentEquals(a, d);
        AssertConsistentLessThan(a, b);
        AssertConsistentLessThan(b, c);
        AssertConsistentLessThan(a, c);
        AssertConsistentLessThan(a, e);
        AssertConsistentLessThan(e, b);
        AssertConsistentLessThan(e, c);
        AssertConsistentLessThan(d, b);
        AssertConsistentLessThan(d, c);
        AssertConsistentLessThan(d, e);
    }

    public virtual void TestToffsComparisonConsistency()
    {
        Toffs a = new Toffs(0, 0);
        Toffs b = new Toffs(1, 2);
        Toffs c = new Toffs(2, 3);
        Toffs d = new Toffs(0, 0);

        AssertConsistentEquals(a, a);
        AssertConsistentEquals(b, b);
        AssertConsistentEquals(c, c);
        AssertConsistentEquals(d, d);
        AssertConsistentEquals(a, d);
        AssertConsistentLessThan(a, b);
        AssertConsistentLessThan(b, c);
        AssertConsistentLessThan(a, c);
        AssertConsistentLessThan(d, b);
        AssertConsistentLessThan(d, c);
    }

    private WeightedPhraseInfo NewInfo(int startOffset, int endOffset, float boost)
    {
        IList<TermInfo> infos = new List<TermInfo>();
        infos.Add(new TermInfo(TestUtil.RandomUnicodeString(Random()), startOffset, endOffset, 0, 0));
        return new WeightedPhraseInfo(infos, boost);
    }

    private void AssertConsistentEquals<T>(T a, T b) where T : IComparable<T>
    {
        AssertEquals(a, b);
        AssertEquals(b, a);
        AssertEquals(a.GetHashCode(), b.GetHashCode());
        AssertEquals(0, a.CompareTo(b));
        AssertEquals(0, b.CompareTo(a));
    }

    private void AssertConsistentLessThan<T>(T a, T b) where T : IComparable<T>
    {
        AssertFalse(a.Equals(b));
        AssertFalse(b.Equals(a));
        AssertFalse(a.GetHashCode() == b.GetHashCode());
        AssertTrue(a.CompareTo(b) < 0);
        AssertTrue(b.CompareTo(a) > 0);
    }

    public virtual void TestMergeOverlappingWeightedPhraseInfoAccumulateBoost()
    {
        IList<TermInfo> infos1 = new List<TermInfo>();
        infos1.Add(new TermInfo("中国", 0, 2, 0, 0));
        infos1.Add(new TermInfo("经济", 3, 5, 1, 1));
        WeightedPhraseInfo wpi1 = new WeightedPhraseInfo(infos1, 2.0F);

        IList<TermInfo> infos2 = new List<TermInfo>();
        infos2.Add(new TermInfo("经济", 3, 5, 1, 1));
        infos2.Add(new TermInfo("发展", 6, 8, 2, 2));
        WeightedPhraseInfo wpi2 = new WeightedPhraseInfo(infos2, 3.0F);

        FieldPhraseList fpl = new FieldPhraseList(new FieldPhraseList[0]);
        fpl.PhraseList.Add(wpi1);

        // This will execute: existWpi.boost += wpi.getBoost();
        fpl.AddIfNoOverlap(wpi2);

        AssertEquals(1, fpl.PhraseList.Count);

        WeightedPhraseInfo merged = fpl.PhraseList[0];

        AssertEquals(5.0F, merged.Boost, 0.0001F);
    }
}
