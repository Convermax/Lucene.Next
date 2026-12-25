using Lucene.Tests.Util;
using static Lucene.Analysis.Hunspell.IAffixCondition;

namespace Lucene.Analysis.Hunspell;

public class TestAffixCondition : LuceneTestCase
{
    public virtual void TestPlainSuffixMatching()
    {
        IAffixCondition condition = IAffixCondition.Compile(AffixKind.Suffix, "b", "ab", "");
        AssertTrue(condition.AcceptsStem("a"));
        AssertFalse(condition.AcceptsStem("b"));
        AssertFalse(condition.AcceptsStem("ab"));
    }

    public virtual void TestPlainPrefixMatching()
    {
        IAffixCondition condition = IAffixCondition.Compile(AffixKind.Prefix, "a", "ab", "");
        AssertFalse(condition.AcceptsStem("ab"));
        AssertTrue(condition.AcceptsStem("b"));
        AssertFalse(condition.AcceptsStem("a"));
    }

    public virtual void TestDotMatching()
    {
        IAffixCondition condition = IAffixCondition.Compile(AffixKind.Prefix, "", "wr.", "");
        AssertTrue(condition.AcceptsStem("wry"));
        AssertTrue(condition.AcceptsStem("wrong"));
        AssertFalse(condition.AcceptsStem("white"));
    }

    public virtual void TestUniqueKey()
    {
        AssertNotEquals(IAffixCondition.UniqueKey(AffixKind.Prefix, "", "x"), IAffixCondition.UniqueKey(AffixKind.Suffix, "", "x"));
        AssertNotEquals(IAffixCondition.UniqueKey(AffixKind.Suffix, "y", "x"), IAffixCondition.UniqueKey(AffixKind.Suffix, "", "x"));
        AssertEquals(AlwaysTrueKey, IAffixCondition.UniqueKey(AffixKind.Prefix, "", "."));
        AssertEquals(AlwaysTrueKey, IAffixCondition.UniqueKey(AffixKind.Suffix, "abc", "abc"));
        AssertEquals(AlwaysTrueKey, IAffixCondition.UniqueKey(AffixKind.Suffix, "abc", "bc"));
        AssertEquals(AlwaysTrueKey, IAffixCondition.UniqueKey(AffixKind.Prefix, "abc", "ab"));
    }

    public virtual void TestConditionHasBracketsIntersectingWithStrip()
    {
        AssertTrue(IAffixCondition.Compile(AffixKind.Suffix, "oj", "[io]j", "").AcceptsStem("whatever"));
        AssertTrue(IAffixCondition.Compile(AffixKind.Suffix, "oj", "o[ioj", "").AcceptsStem("whatever"));
    }

    public virtual void TestImpossibleCondition()
    {
        AssertEquals(AlwaysFalse, IAffixCondition.Compile(AffixKind.Suffix, "a", "b", ""));
    }

    public virtual void TestNonHunspellPatternCharacters()
    {
        AssertEquals(AlwaysFalse, IAffixCondition.Compile(AffixKind.Suffix, "x", "(^ax)", ""));
        AssertEquals(AlwaysFalse, IAffixCondition.Compile(AffixKind.Suffix, "x", "(^.x)", ""));
        AssertEquals(AlwaysFalse, IAffixCondition.Compile(AffixKind.Suffix, "x", "[z](^ax)", ""));
        AssertEquals(AlwaysFalse, IAffixCondition.Compile(AffixKind.Suffix, "x", "(^ax)[z]", ""));
    }
}
