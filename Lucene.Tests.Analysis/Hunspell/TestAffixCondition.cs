using Lucene.Tests.Util;
using static Lucene.Analysis.Hunspell.IAffixCondition;
using static Lucene.Analysis.Hunspell.AffixKind;

namespace Lucene.Analysis.Hunspell;

public class TestAffixCondition : LuceneTestCase
{
    public virtual void TestPlainSuffixMatching()
    {
        IAffixCondition condition = IAffixCondition.Compile(SUFFIX, "b", "ab", "");
        AssertTrue(condition.AcceptsStem("a"));
        AssertFalse(condition.AcceptsStem("b"));
        AssertFalse(condition.AcceptsStem("ab"));
    }

    public virtual void TestPlainPrefixMatching()
    {
        IAffixCondition condition = IAffixCondition.Compile(PREFIX, "a", "ab", "");
        AssertFalse(condition.AcceptsStem("ab"));
        AssertTrue(condition.AcceptsStem("b"));
        AssertFalse(condition.AcceptsStem("a"));
    }

    public virtual void TestDotMatching()
    {
        IAffixCondition condition = IAffixCondition.Compile(PREFIX, "", "wr.", "");
        AssertTrue(condition.AcceptsStem("wry"));
        AssertTrue(condition.AcceptsStem("wrong"));
        AssertFalse(condition.AcceptsStem("white"));
    }

    public virtual void TestUniqueKey()
    {
        AssertNotEquals(IAffixCondition.UniqueKey(PREFIX, "", "x"), IAffixCondition.UniqueKey(SUFFIX, "", "x"));
        AssertNotEquals(IAffixCondition.UniqueKey(SUFFIX, "y", "x"), IAffixCondition.UniqueKey(SUFFIX, "", "x"));
        AssertEquals(ALWAYS_TRUE_KEY, IAffixCondition.UniqueKey(PREFIX, "", "."));
        AssertEquals(ALWAYS_TRUE_KEY, IAffixCondition.UniqueKey(SUFFIX, "abc", "abc"));
        AssertEquals(ALWAYS_TRUE_KEY, IAffixCondition.UniqueKey(SUFFIX, "abc", "bc"));
        AssertEquals(ALWAYS_TRUE_KEY, IAffixCondition.UniqueKey(PREFIX, "abc", "ab"));
    }

    public virtual void TestConditionHasBracketsIntersectingWithStrip()
    {
        AssertTrue(IAffixCondition.Compile(SUFFIX, "oj", "[io]j", "").AcceptsStem("whatever"));
        AssertTrue(IAffixCondition.Compile(SUFFIX, "oj", "o[ioj", "").AcceptsStem("whatever"));
    }

    public virtual void TestImpossibleCondition()
    {
        AssertEquals(ALWAYS_FALSE, IAffixCondition.Compile(SUFFIX, "a", "b", ""));
    }

    public virtual void TestNonHunspellPatternCharacters()
    {
        AssertEquals(ALWAYS_FALSE, IAffixCondition.Compile(SUFFIX, "x", "(^ax)", ""));
        AssertEquals(ALWAYS_FALSE, IAffixCondition.Compile(SUFFIX, "x", "(^.x)", ""));
        AssertEquals(ALWAYS_FALSE, IAffixCondition.Compile(SUFFIX, "x", "[z](^ax)", ""));
        AssertEquals(ALWAYS_FALSE, IAffixCondition.Compile(SUFFIX, "x", "(^ax)[z]", ""));
    }
}
