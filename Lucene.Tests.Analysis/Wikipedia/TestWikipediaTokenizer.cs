using static Lucene.Analysis.Wikipedia.WikipediaTokenizer;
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
using static Lucene.Analysis.Wikipedia.WikipediaTokenizer;

namespace Lucene.Analysis.Wikipedia;
public class TestWikipediaTokenizer : BaseTokenStreamTestCase
{
    protected static readonly string LINK_PHRASES = "click [[link here again]] click [http://lucene.apache.org here again] [[Category:a b c d]]";
    public virtual void TestSimple()
    {
        string text = "This is a [[Category:foo]]";
        WikipediaTokenizer tf = new WikipediaTokenizer(NewAttributeFactory(), WikipediaTokenizer.TOKENS_ONLY, Collections.EmptySet<string>());
        tf.SetReader(new System.IO.StringReader(text));
        AssertTokenStreamContents(tf, new string[] { "This", "is", "a", "foo" }, new int[] { 0, 5, 8, 21 }, new int[] { 4, 7, 9, 24 }, new string[] { "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", CATEGORY }, new int[] { 1, 1, 1, 1 }, text.Length);
    }

    public virtual void TestHandwritten()
    {
        // make sure all tokens are in only one type
        string test = "[[link]] This is a [[Category:foo]] Category  This is a linked [[:Category:bar none withstanding]] " + "Category This is (parens) This is a [[link]]  This is an external URL [http://lucene.apache.org] " + "Here is ''italics'' and ''more italics'', '''bold''' and '''''five quotes''''' " + " This is a [[link|display info]]  This is a period.  Here is $3.25 and here is 3.50.  Here's Johnny.  " + "==heading== ===sub head=== followed by some text  [[Category:blah| ]] " + "''[[Category:ital_cat]]''  here is some that is ''italics [[Category:foo]] but is never closed." + "'''same [[Category:foo]] goes for this '''''and2 [[Category:foo]] and this" + " [http://foo.boo.com/test/test/ Test Test] [http://foo.boo.com/test/test/test.html Test Test]" + " [http://foo.boo.com/test/test/test.html?g=b&c=d Test Test] <ref>Citation</ref> <sup>martian</sup> <span class=\"glue\">code</span>";
        WikipediaTokenizer tf = new WikipediaTokenizer(NewAttributeFactory(), WikipediaTokenizer.TOKENS_ONLY, Collections.EmptySet<string>());
        tf.SetReader(new System.IO.StringReader(test));
        AssertTokenStreamContents(tf, new string[] { "link", "This", "is", "a", "foo", "Category", "This", "is", "a", "linked", "bar", "none", "withstanding", "Category", "This", "is", "parens", "This", "is", "a", "link", "This", "is", "an", "external", "URL", "http://lucene.apache.org", "Here", "is", "italics", "and", "more", "italics", "bold", "and", "five", "quotes", "This", "is", "a", "link", "display", "info", "This", "is", "a", "period", "Here", "is", "3.25", "and", "here", "is", "3.50", "Here's", "Johnny", "heading", "sub", "head", "followed", "by", "some", "text", "blah", "ital", "cat", "here", "is", "some", "that", "is", "italics", "foo", "but", "is", "never", "closed", "same", "foo", "goes", "for", "this", "and2", "foo", "and", "this", "http://foo.boo.com/test/test/", "Test", "Test", "http://foo.boo.com/test/test/test.html", "Test", "Test", "http://foo.boo.com/test/test/test.html?g=b&c=d", "Test", "Test", "Citation", "martian", "code" }, new string[] { INTERNAL_LINK, "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", CATEGORY, "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", CATEGORY, CATEGORY, CATEGORY, "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", INTERNAL_LINK, "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", EXTERNAL_LINK_URL, "<ALPHANUM>", "<ALPHANUM>", ITALICS, "<ALPHANUM>", ITALICS, ITALICS, BOLD, "<ALPHANUM>", BOLD_ITALICS, BOLD_ITALICS, "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", INTERNAL_LINK, INTERNAL_LINK, INTERNAL_LINK, "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<NUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<NUM>", "<APOSTROPHE>", "<ALPHANUM>", HEADING, SUB_HEADING, SUB_HEADING, "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", CATEGORY, CATEGORY, CATEGORY, "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", ITALICS, CATEGORY, "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", BOLD, CATEGORY, "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", BOLD_ITALICS, CATEGORY, "<ALPHANUM>", "<ALPHANUM>", EXTERNAL_LINK_URL, EXTERNAL_LINK, EXTERNAL_LINK, EXTERNAL_LINK_URL, EXTERNAL_LINK, EXTERNAL_LINK, EXTERNAL_LINK_URL, EXTERNAL_LINK, EXTERNAL_LINK, CITATION, "<ALPHANUM>", "<ALPHANUM>" });
    }

    public virtual void TestLinkPhrases()
    {
        WikipediaTokenizer tf = new WikipediaTokenizer(NewAttributeFactory(), WikipediaTokenizer.TOKENS_ONLY, Collections.EmptySet<string>());
        tf.SetReader(new System.IO.StringReader(LINK_PHRASES));
        CheckLinkPhrases(tf);
    }

    private void CheckLinkPhrases(WikipediaTokenizer tf)
    {
        AssertTokenStreamContents(tf, new string[] { "click", "link", "here", "again", "click", "http://lucene.apache.org", "here", "again", "a", "b", "c", "d" }, new int[] { 1, 1, 1, 1, 1, 1, 0, 1, 1, 1, 1, 1 });
    }

    public virtual void TestLinks()
    {
        string test = "[http://lucene.apache.org/java/docs/index.html#news here] [http://lucene.apache.org/java/docs/index.html?b=c here] [https://lucene.apache.org/java/docs/index.html?b=c here]";
        WikipediaTokenizer tf = new WikipediaTokenizer(NewAttributeFactory(), WikipediaTokenizer.TOKENS_ONLY, Collections.EmptySet<string>());
        tf.SetReader(new System.IO.StringReader(test));
        AssertTokenStreamContents(tf, new string[] { "http://lucene.apache.org/java/docs/index.html#news", "here", "http://lucene.apache.org/java/docs/index.html?b=c", "here", "https://lucene.apache.org/java/docs/index.html?b=c", "here" }, new string[] { EXTERNAL_LINK_URL, EXTERNAL_LINK, EXTERNAL_LINK_URL, EXTERNAL_LINK, EXTERNAL_LINK_URL, EXTERNAL_LINK });
    }

    public virtual void TestLucene1133()
    {
        HashSet<string> untoks = new HashSet<string>();
        untoks.Add(WikipediaTokenizer.CATEGORY);
        untoks.Add(WikipediaTokenizer.ITALICS);
        // should be exactly the same, regardless of untoks
        WikipediaTokenizer tf = new WikipediaTokenizer(NewAttributeFactory(), WikipediaTokenizer.TOKENS_ONLY, untoks);
        tf.SetReader(new System.IO.StringReader(LINK_PHRASES));
        CheckLinkPhrases(tf);
        string test = "[[Category:a b c d]] [[Category:e f g]] [[link here]] [[link there]] ''italics here'' something ''more italics'' [[Category:h   i   j]]";
        tf = new WikipediaTokenizer(WikipediaTokenizer.UNTOKENIZED_ONLY, untoks);
        tf.SetReader(new System.IO.StringReader(test));
        AssertTokenStreamContents(tf, new string[] { "a b c d", "e f g", "link", "here", "link", "there", "italics here", "something", "more italics", "h   i   j" }, new int[] { 11, 32, 42, 47, 56, 61, 71, 86, 98, 124 }, new int[] { 18, 37, 46, 51, 60, 66, 83, 95, 110, 133 }, new int[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 });
    }

    public virtual void TestBoth()
    {
        HashSet<string> untoks = new HashSet<string>();
        untoks.Add(WikipediaTokenizer.CATEGORY);
        untoks.Add(WikipediaTokenizer.ITALICS);
        string test = "[[Category:a b c d]] [[Category:e f g]] [[link here]] [[link there]] ''italics here'' something ''more italics'' [[Category:h   i   j]]";
        // should output all the individual tokens plus the untokenized tokens as well.  Untokenized
        // tokens
        WikipediaTokenizer tf = new WikipediaTokenizer(NewAttributeFactory(), WikipediaTokenizer.BOTH, untoks);
        tf.SetReader(new System.IO.StringReader(test));
        AssertTokenStreamContents(tf, new string[] { "a b c d", "a", "b", "c", "d", "e f g", "e", "f", "g", "link", "here", "link", "there", "italics here", "italics", "here", "something", "more italics", "more", "italics", "h   i   j", "h", "i", "j" }, new int[] { 11, 11, 13, 15, 17, 32, 32, 34, 36, 42, 47, 56, 61, 71, 71, 79, 86, 98, 98, 103, 124, 124, 128, 132 }, new int[] { 18, 12, 14, 16, 18, 37, 33, 35, 37, 46, 51, 60, 66, 83, 78, 83, 95, 110, 102, 110, 133, 125, 129, 133 }, new int[] { 1, 0, 1, 1, 1, 1, 0, 1, 1, 1, 1, 1, 1, 1, 0, 1, 1, 1, 0, 1, 1, 0, 1, 1 });
        // now check the flags, TODO: add way to check flags from BaseTokenStreamTestCase?
        tf = new WikipediaTokenizer(NewAttributeFactory(), WikipediaTokenizer.BOTH, untoks);
        tf.SetReader(new System.IO.StringReader(test));
        int[] expectedFlags = new int[]
        {
            UNTOKENIZED_TOKEN_FLAG,
            0,
            0,
            0,
            0,
            UNTOKENIZED_TOKEN_FLAG,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            UNTOKENIZED_TOKEN_FLAG,
            0,
            0,
            0,
            UNTOKENIZED_TOKEN_FLAG,
            0,
            0,
            UNTOKENIZED_TOKEN_FLAG,
            0,
            0,
            0
        };
        Lucene.Analysis.Tokenattributes.FlagsAttribute flagsAtt = tf.AddAttribute<Tokenattributes.FlagsAttribute>(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute));
        tf.Reset();
        for (int i = 0; i < expectedFlags.Length; i++)
        {
            AssertTrue(tf.IncrementToken());
            AssertEquals("flags " + i, expectedFlags[i], flagsAtt.GetFlags());
        }

        AssertFalse(tf.IncrementToken());
        tf.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer a = new AnonymousAnalyzer();
        // TODO: properly support positionLengthAttribute
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER, 20, false, false);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new WikipediaTokenizer(NewAttributeFactory(), WikipediaTokenizer.TOKENS_ONLY, Collections.EmptySet<string>());
            return new TokenStreamComponents(tokenizer, tokenizer);
        }
    }

    /// <summary>
    /// blast some random large strings through the analyzer
    /// </summary>
    public virtual void TestRandomHugeStrings()
    {
        Random random = Random();
        Analyzer a = new AnonymousAnalyzer1();
        // TODO: properly support positionLengthAttribute
        CheckRandomData(random, a, 10 * RANDOM_MULTIPLIER, 8192, false, false);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new WikipediaTokenizer(NewAttributeFactory(), WikipediaTokenizer.TOKENS_ONLY, Collections.EmptySet<string>());
            return new TokenStreamComponents(tokenizer, tokenizer);
        }
    }
}