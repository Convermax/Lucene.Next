using Lucene.Analysis;
using static Lucene.Analysis.Pattern.PatternTypingFilter;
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

namespace Lucene.Analysis.Pattern;
public class TestPatternTypingFilter : BaseTokenStreamTestCase
{
    /// <summary>
    /// Test the straight forward cases. When all flags match the token should be dropped
    /// </summary>
    public virtual void TestPatterns()
    {
        Token tokenA1 = new Token("One", 0, 2);
        Token tokenA2 = new Token("401(k)", 4, 9);
        Token tokenA3 = new Token("two", 11, 13);
        Token tokenB1 = new Token("three", 15, 19);
        Token tokenB2 = new Token("401k", 21, 24);
        TokenStream ts = new CannedTokenStream(tokenA1, tokenA2, tokenA3, tokenB1, tokenB2);
        // 2 ^(\d+)\(?([a-z])\)?$ ::: legal2_$1_$2
        ts = new PatternTypingFilter(ts, new PatternTypingRule(new Regex("^(\\d+)\\(?([a-z])\\)?$", RegexOptions.Compiled), 2, "legal2_$1_$2"));
        AssertTokenStreamContents(ts, new string[] { "One", "401(k)", "two", "three", "401k" }, null, null, new string[] { "word", "legal2_401_k", "word", "word", "legal2_401_k" }, null, null, null, null, null, false, null, new int[] { 0, 2, 0, 0, 2 });
    }

    public virtual void TestFirstPatternWins()
    {
        Token tokenA1 = new Token("One", 0, 2);
        Token tokenA3 = new Token("forty-two", 11, 13);
        Token tokenB1 = new Token("4-2", 15, 19);
        TokenStream ts = new CannedTokenStream(tokenA1, tokenA3, tokenB1);
        // 2 ^(\d+)\(?([a-z])\)?$ ::: legal2_$1_$2
        PatternTypingRule p1 = new PatternTypingRule(new Regex("^(\\d+)-(\\d+)$", RegexOptions.Compiled), 6, "$1_hnum_$2");
        PatternTypingRule p2 = new PatternTypingRule(new Regex("^(\\w+)-(\\w+)$", RegexOptions.Compiled), 2, "$1_hword_$2");
        // 101
        ts = new PatternTypingFilter(ts, p1, p2);
        AssertTokenStreamContents(ts, new string[] { "One", "forty-two", "4-2" }, null, null, new string[] { "word", "forty_hword_two", "4_hnum_2" }, null, null, null, null, null, false, null, new int[] { 0, 2, 6 });
    }
}