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
        AssertTokenStreamContents(new LowerCaseFilterMock(new PatternKeywordMarkerFilter(WhitespaceMockTokenizer("The quIck browN LuceneFox Jumps"), new Regex("[a-zA-Z]+[fF]ox", RegexOptions.Compiled))), output);
        output = new string[]
        {
            "the",
            "quick",
            "brown",
            "lucenefox",
            "jumps"
        };
        AssertTokenStreamContents(new LowerCaseFilterMock(new PatternKeywordMarkerFilter(WhitespaceMockTokenizer("The quIck browN LuceneFox Jumps"), new Regex("[a-zA-Z]+[f]ox", RegexOptions.Compiled))), output);
    }

    // LUCENE-2901
    public virtual void TestComposition()
    {
        TokenStream ts = new LowerCaseFilterMock(new SetKeywordMarkerFilter(new SetKeywordMarkerFilter(WhitespaceMockTokenizer("Dogs Trees Birds Houses"), new CharArraySet(AsSet("Birds", "Houses"), false)), new CharArraySet(AsSet("Dogs", "Trees"), false)));
        AssertTokenStreamContents(ts, new string[] { "Dogs", "Trees", "Birds", "Houses" });
        ts = new LowerCaseFilterMock(new PatternKeywordMarkerFilter(new PatternKeywordMarkerFilter(WhitespaceMockTokenizer("Dogs Trees Birds Houses"), new Regex("Birds|Houses", RegexOptions.Compiled)), new Regex("Dogs|Trees", RegexOptions.Compiled)));
        AssertTokenStreamContents(ts, new string[] { "Dogs", "Trees", "Birds", "Houses" });
        ts = new LowerCaseFilterMock(new SetKeywordMarkerFilter(new PatternKeywordMarkerFilter(WhitespaceMockTokenizer("Dogs Trees Birds Houses"), new Regex("Birds|Houses", RegexOptions.Compiled)), new CharArraySet(AsSet("Dogs", "Trees"), false)));
        AssertTokenStreamContents(ts, new string[] { "Dogs", "Trees", "Birds", "Houses" });
    }

    public sealed class LowerCaseFilterMock : TokenFilter
    {
        private readonly CharTermAttribute termAtt;
        private readonly KeywordAttribute keywordAttr;
        public LowerCaseFilterMock(TokenStream @in) : base(@in)
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            keywordAttr = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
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