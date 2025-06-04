using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Miscellaneous;
public class TestKeywordMarkerFilter : BaseTokenStreamTestCase
{
    [Test]
    public virtual void TestSetFilterIncrementToken()
    {
        CharArraySet set = new CharArraySet(5, true);
        set.Add("lucenefox");
        string[] output = new string[]
        {
            "the",
            "quick",
            "brown",
            "LuceneFox",
            "jumps"
        };
        AssertTokenStreamContents(new LowerCaseFilterMock(new SetKeywordMarkerFilter(WhitespaceMockTokenizer("The quIck browN LuceneFox Jumps"), set)), output);
        CharArraySet mixedCaseSet = new CharArraySet(AsSet("LuceneFox"), false);
        AssertTokenStreamContents(new LowerCaseFilterMock(new SetKeywordMarkerFilter(WhitespaceMockTokenizer("The quIck browN LuceneFox Jumps"), mixedCaseSet)), output);
        CharArraySet set2 = set;
        AssertTokenStreamContents(new LowerCaseFilterMock(new SetKeywordMarkerFilter(WhitespaceMockTokenizer("The quIck browN LuceneFox Jumps"), set2)), output);
    }

    [Test]
    public virtual void TestPatternFilterIncrementToken()
    {
        string[] output = new string[]
        {
            "the",
            "quick",
            "brown",
            "LuceneFox",
            "jumps"
        };
        AssertTokenStreamContents(new LowerCaseFilterMock(new PatternKeywordMarkerFilter(WhitespaceMockTokenizer("The quIck browN LuceneFox Jumps"), Pattern.Compile("[a-zA-Z]+[fF]ox"))), output);
        output = new string[]
        {
            "the",
            "quick",
            "brown",
            "lucenefox",
            "jumps"
        };
        AssertTokenStreamContents(new LowerCaseFilterMock(new PatternKeywordMarkerFilter(WhitespaceMockTokenizer("The quIck browN LuceneFox Jumps"), Pattern.Compile("[a-zA-Z]+[f]ox"))), output);
    }

    // LUCENE-2901
    public virtual void TestComposition()
    {
        TokenStream ts = new LowerCaseFilterMock(new SetKeywordMarkerFilter(new SetKeywordMarkerFilter(WhitespaceMockTokenizer("Dogs Trees Birds Houses"), new CharArraySet(AsSet("Birds", "Houses"), false)), new CharArraySet(AsSet("Dogs", "Trees"), false)));
        AssertTokenStreamContents(ts, new string[] { "Dogs", "Trees", "Birds", "Houses" });
        ts = new LowerCaseFilterMock(new PatternKeywordMarkerFilter(new PatternKeywordMarkerFilter(WhitespaceMockTokenizer("Dogs Trees Birds Houses"), Pattern.Compile("Birds|Houses")), Pattern.Compile("Dogs|Trees")));
        AssertTokenStreamContents(ts, new string[] { "Dogs", "Trees", "Birds", "Houses" });
        ts = new LowerCaseFilterMock(new SetKeywordMarkerFilter(new PatternKeywordMarkerFilter(WhitespaceMockTokenizer("Dogs Trees Birds Houses"), Pattern.Compile("Birds|Houses")), new CharArraySet(AsSet("Dogs", "Trees"), false)));
        AssertTokenStreamContents(ts, new string[] { "Dogs", "Trees", "Birds", "Houses" });
    }

    public sealed class LowerCaseFilterMock : TokenFilter
    {
        private readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
        private readonly KeywordAttribute keywordAttr = AddAttribute(typeof(KeywordAttribute));
        public LowerCaseFilterMock(TokenStream @in) : base(@in)
        {
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                if (!keywordAttr.IsKeyword())
                {
                    string term = termAtt.ToString().ToLowerCase(Locale.ROOT);
                    termAtt.SetEmpty().Append(term);
                }

                return true;
            }

            return false;
        }
    }
}