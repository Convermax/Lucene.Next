using Lucene.Analysis;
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

namespace Lucene.Analysis.Wikipedia;
public class TestWikipediaTokenizerFactory : BaseTokenStreamFactoryTestCase
{
    private readonly string WIKIPEDIA = "Wikipedia";
    private readonly string TOKEN_OUTPUT = "tokenOutput";
    private readonly string UNTOKENIZED_TYPES = "untokenizedTypes";
    public virtual void TestTokenizer()
    {
        string text = "This is a [[Category:foo]]";
        Tokenizer tf = TokenizerFactory(WIKIPEDIA).Create(NewAttributeFactory());
        tf.SetReader(new System.IO.StringReader(text));
        AssertTokenStreamContents(tf, new string[] { "This", "is", "a", "foo" }, new int[] { 0, 5, 8, 21 }, new int[] { 4, 7, 9, 24 }, new string[] { "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", WikipediaTokenizer.CATEGORY }, new int[] { 1, 1, 1, 1 }, text.Length);
    }

    public virtual void TestTokenizerTokensOnly()
    {
        string text = "This is a [[Category:foo]]";
        Tokenizer tf = TokenizerFactory(WIKIPEDIA, TOKEN_OUTPUT, Convert.ToString(WikipediaTokenizer.TOKENS_ONLY)).Create(NewAttributeFactory());
        tf.SetReader(new System.IO.StringReader(text));
        AssertTokenStreamContents(tf, new string[] { "This", "is", "a", "foo" }, new int[] { 0, 5, 8, 21 }, new int[] { 4, 7, 9, 24 }, new string[] { "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", WikipediaTokenizer.CATEGORY }, new int[] { 1, 1, 1, 1 }, text.Length);
    }

    public virtual void TestTokenizerUntokenizedOnly()
    {
        string test = "[[Category:a b c d]] [[Category:e f g]] [[link here]] [[link there]] ''italics here'' something ''more italics'' [[Category:h   i   j]]";
        Tokenizer tf = TokenizerFactory(WIKIPEDIA, TOKEN_OUTPUT, Convert.ToString(WikipediaTokenizer.UNTOKENIZED_ONLY), UNTOKENIZED_TYPES, WikipediaTokenizer.CATEGORY + ", " + WikipediaTokenizer.ITALICS).Create(NewAttributeFactory());
        tf.SetReader(new System.IO.StringReader(test));
        AssertTokenStreamContents(tf, new string[] { "a b c d", "e f g", "link", "here", "link", "there", "italics here", "something", "more italics", "h   i   j" }, new int[] { 11, 32, 42, 47, 56, 61, 71, 86, 98, 124 }, new int[] { 18, 37, 46, 51, 60, 66, 83, 95, 110, 133 }, new int[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 });
    }

    public virtual void TestTokenizerBoth()
    {
        string test = "[[Category:a b c d]] [[Category:e f g]] [[link here]] [[link there]] ''italics here'' something ''more italics'' [[Category:h   i   j]]";
        Tokenizer tf = TokenizerFactory(WIKIPEDIA, TOKEN_OUTPUT, Convert.ToString(WikipediaTokenizer.BOTH), UNTOKENIZED_TYPES, WikipediaTokenizer.CATEGORY + ", " + WikipediaTokenizer.ITALICS).Create(NewAttributeFactory());
        tf.SetReader(new System.IO.StringReader(test));
        AssertTokenStreamContents(tf, new string[] { "a b c d", "a", "b", "c", "d", "e f g", "e", "f", "g", "link", "here", "link", "there", "italics here", "italics", "here", "something", "more italics", "more", "italics", "h   i   j", "h", "i", "j" }, new int[] { 11, 11, 13, 15, 17, 32, 32, 34, 36, 42, 47, 56, 61, 71, 71, 79, 86, 98, 98, 103, 124, 124, 128, 132 }, new int[] { 18, 12, 14, 16, 18, 37, 33, 35, 37, 46, 51, 60, 66, 83, 78, 83, 95, 110, 102, 110, 133, 125, 129, 133 }, new int[] { 1, 0, 1, 1, 1, 1, 0, 1, 1, 1, 1, 1, 1, 1, 0, 1, 1, 1, 0, 1, 1, 0, 1, 1 });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => TokenizerFactory(WIKIPEDIA, "bogusArg", "bogusValue").Create(NewAttributeFactory())));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }

    public virtual void TestIllegalArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => TokenizerFactory(WIKIPEDIA, TOKEN_OUTPUT, "-1").Create(NewAttributeFactory())));
        AssertTrue(expected.GetMessage().Contains("tokenOutput must be TOKENS_ONLY, UNTOKENIZED_ONLY or BOTH"));
    }
}