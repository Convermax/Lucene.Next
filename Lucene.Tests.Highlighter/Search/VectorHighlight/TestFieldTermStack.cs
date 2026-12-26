using Lucene.Index;
using Lucene.Tests.Util;
using TermInfo = Lucene.Search.VectorHighlight.FieldTermStack.TermInfo;

namespace Lucene.Search.VectorHighlight;

public class TestFieldTermStack : AbstractTestCase
{
    public virtual void Test1Term()
    {
        MakeIndex();

        FieldQuery fq = new FieldQuery(Tq("a"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(6, stack.termList.Count);
        AssertEquals("a(0,1,0)", stack.Pop().ToString());
        AssertEquals("a(2,3,1)", stack.Pop().ToString());
        AssertEquals("a(4,5,2)", stack.Pop().ToString());
        AssertEquals("a(12,13,6)", stack.Pop().ToString());
        AssertEquals("a(28,29,14)", stack.Pop().ToString());
        AssertEquals("a(32,33,16)", stack.Pop().ToString());
    }

    public virtual void Test2Terms()
    {
        MakeIndex();

        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(Tq("b"), Occur.Should);
        query.Add(Tq("c"), Occur.Should);
        FieldQuery fq = new FieldQuery(query.Build(), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(8, stack.termList.Count);
        AssertEquals("b(6,7,3)", stack.Pop().ToString());
        AssertEquals("b(8,9,4)", stack.Pop().ToString());
        AssertEquals("c(10,11,5)", stack.Pop().ToString());
        AssertEquals("b(14,15,7)", stack.Pop().ToString());
        AssertEquals("b(16,17,8)", stack.Pop().ToString());
        AssertEquals("c(18,19,9)", stack.Pop().ToString());
        AssertEquals("b(26,27,13)", stack.Pop().ToString());
        AssertEquals("b(30,31,15)", stack.Pop().ToString());
    }

    public virtual void Test1Phrase()
    {
        MakeIndex();

        FieldQuery fq = new FieldQuery(PqF("c", "d"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(3, stack.termList.Count);
        AssertEquals("c(10,11,5)", stack.Pop().ToString());
        AssertEquals("c(18,19,9)", stack.Pop().ToString());
        AssertEquals("d(20,21,10)", stack.Pop().ToString());
    }

    private void MakeIndex()
    {
        //           111111111122222
        // 0123456789012345678901234 (offsets)
        // a a a b b c a b b c d e f
        // 0 1 2 3 4 5 6 7 8 9101112 (position)
        string value1 = "a a a b b c a b b c d e f";
        // 222233333
        // 678901234 (offsets)
        // b a b a f
        // 1314151617 (position)
        string value2 = "b a b a f";

        Make1dmfIndex(value1, value2);
    }

    public virtual void Test1TermB()
    {
        MakeIndexB();

        FieldQuery fq = new FieldQuery(Tq("ab"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(2, stack.termList.Count);
        AssertEquals("ab(2,4,2)", stack.Pop().ToString());
        AssertEquals("ab(6,8,6)", stack.Pop().ToString());
    }

    public virtual void Test2TermsB()
    {
        MakeIndexB();

        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(Tq("bc"), Occur.Should);
        query.Add(Tq("ef"), Occur.Should);
        FieldQuery fq = new FieldQuery(query.Build(), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(3, stack.termList.Count);
        AssertEquals("bc(4,6,4)", stack.Pop().ToString());
        AssertEquals("bc(8,10,8)", stack.Pop().ToString());
        AssertEquals("ef(11,13,11)", stack.Pop().ToString());
    }

    public virtual void Test1PhraseB()
    {
        MakeIndexB();

        FieldQuery fq = new FieldQuery(PqF("ab", "bb"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(4, stack.termList.Count);
        AssertEquals("ab(2,4,2)", stack.Pop().ToString());
        AssertEquals("bb(3,5,3)", stack.Pop().ToString());
        AssertEquals("ab(6,8,6)", stack.Pop().ToString());
        AssertEquals("bb(7,9,7)", stack.Pop().ToString());
    }

    private void MakeIndexB()
    {
        //                             1 11 11
        // 01 12 23 34 45 56 67 78 89 90 01 12 (offsets)
        // aa|aa|ab|bb|bc|ca|ab|bb|bc|cd|de|ef
        //  0  1  2  3  4  5  6  7  8  9 10 11 (position)
        string value = "aaabbcabbcdef";

        Make1dmfIndexB(value);
    }

    public virtual void Test1PhraseShortMV()
    {
        MakeIndexShortMV();

        FieldQuery fq = new FieldQuery(Tq("d"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(1, stack.termList.Count);
        AssertEquals("d(9,10,3)", stack.Pop().ToString());
    }

    public virtual void Test1PhraseLongMV()
    {
        MakeIndexLongMV();

        FieldQuery fq = new FieldQuery(PqF("search", "engines"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(4, stack.termList.Count);
        AssertEquals("search(102,108,14)", stack.Pop().ToString());
        AssertEquals("engines(109,116,15)", stack.Pop().ToString());
        AssertEquals("search(157,163,24)", stack.Pop().ToString());
        AssertEquals("engines(164,171,25)", stack.Pop().ToString());
    }

    public virtual void Test1PhraseMVB()
    {
        MakeIndexLongMVB();

        FieldQuery fq = new FieldQuery(PqF("sp", "pe", "ee", "ed"), true, true); // "speed" -(2gram)-> "sp","pe","ee","ed"
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(4, stack.termList.Count);
        AssertEquals("sp(88,90,61)", stack.Pop().ToString());
        AssertEquals("pe(89,91,62)", stack.Pop().ToString());
        AssertEquals("ee(90,92,63)", stack.Pop().ToString());
        AssertEquals("ed(91,93,64)", stack.Pop().ToString());
    }

    public virtual void TestWildcard()
    {
        MakeIndexLongMV();
        FieldQuery fq = new FieldQuery(new WildcardQuery(new Term(F, "th*e")), reader, true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(4, stack.termList.Count);
        AssertEquals("the(15,18,2)", stack.Pop().ToString());
        AssertEquals("these(133,138,20)", stack.Pop().ToString());
        AssertEquals("the(153,156,23)", stack.Pop().ToString());
        AssertEquals("the(195,198,31)", stack.Pop().ToString());
    }

    public virtual void TestTermInfoComparisonConsistency()
    {
        TermInfo a = new TermInfo(TestUtil.RandomUnicodeString(Random()), 0, 0, 0, 1);
        TermInfo b = new TermInfo(TestUtil.RandomUnicodeString(Random()), 0, 0, 1, 1);
        TermInfo c = new TermInfo(TestUtil.RandomUnicodeString(Random()), 0, 0, 2, 1);
        TermInfo d = new TermInfo(TestUtil.RandomUnicodeString(Random()), 0, 0, 0, 1);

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
}
