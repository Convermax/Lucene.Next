using static Lucene.Analysis.Hunspell.AffixCondition;
using static Lucene.Analysis.Hunspell.AffixKind;
using Lucene.Tests.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Analysis.Hunspell;
public class TestAffixCondition : LuceneTestCase
{
    public virtual void TestPlainSuffixMatching()
    {
        AffixCondition condition = AffixCondition.Compile(SUFFIX, "b", "ab", "");
        AssertTrue(condition.AcceptsStem("a"));
        AssertFalse(condition.AcceptsStem("b"));
        AssertFalse(condition.AcceptsStem("ab"));
    }

    public virtual void TestPlainPrefixMatching()
    {
        AffixCondition condition = AffixCondition.Compile(PREFIX, "a", "ab", "");
        AssertFalse(condition.AcceptsStem("ab"));
        AssertTrue(condition.AcceptsStem("b"));
        AssertFalse(condition.AcceptsStem("a"));
    }

    public virtual void TestDotMatching()
    {
        AffixCondition condition = AffixCondition.Compile(PREFIX, "", "wr.", "");
        AssertTrue(condition.AcceptsStem("wry"));
        AssertTrue(condition.AcceptsStem("wrong"));
        AssertFalse(condition.AcceptsStem("white"));
    }

    public virtual void TestUniqueKey()
    {
        AssertNotEquals(AffixCondition.UniqueKey(PREFIX, "", "x"), AffixCondition.UniqueKey(SUFFIX, "", "x"));
        AssertNotEquals(AffixCondition.UniqueKey(SUFFIX, "y", "x"), AffixCondition.UniqueKey(SUFFIX, "", "x"));
        AssertEquals(ALWAYS_TRUE_KEY, AffixCondition.UniqueKey(PREFIX, "", "."));
        AssertEquals(ALWAYS_TRUE_KEY, AffixCondition.UniqueKey(SUFFIX, "abc", "abc"));
        AssertEquals(ALWAYS_TRUE_KEY, AffixCondition.UniqueKey(SUFFIX, "abc", "bc"));
        AssertEquals(ALWAYS_TRUE_KEY, AffixCondition.UniqueKey(PREFIX, "abc", "ab"));
    }

    public virtual void TestConditionHasBracketsIntersectingWithStrip()
    {
        AssertTrue(AffixCondition.Compile(SUFFIX, "oj", "[io]j", "").AcceptsStem("whatever"));
        AssertTrue(AffixCondition.Compile(SUFFIX, "oj", "o[ioj", "").AcceptsStem("whatever"));
    }

    public virtual void TestImpossibleCondition()
    {
        AssertEquals(ALWAYS_FALSE, AffixCondition.Compile(SUFFIX, "a", "b", ""));
    }

    public virtual void TestNonHunspellPatternCharacters()
    {
        AssertEquals(ALWAYS_FALSE, AffixCondition.Compile(SUFFIX, "x", "(^ax)", ""));
        AssertEquals(ALWAYS_FALSE, AffixCondition.Compile(SUFFIX, "x", "(^.x)", ""));
        AssertEquals(ALWAYS_FALSE, AffixCondition.Compile(SUFFIX, "x", "[z](^ax)", ""));
        AssertEquals(ALWAYS_FALSE, AffixCondition.Compile(SUFFIX, "x", "(^ax)[z]", ""));
    }
}