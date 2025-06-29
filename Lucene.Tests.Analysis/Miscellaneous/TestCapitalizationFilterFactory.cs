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

namespace Lucene.Analysis.Miscellaneous;
public class TestCapitalizationFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestCapitalization()
    {
        System.IO.TextReader reader = new System.IO.StringReader("kiTTEN");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "keep", "and the it BIG", "onlyFirstWord", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Kitten" });
    }

    public virtual void TestCapitalization2()
    {
        System.IO.TextReader reader = new System.IO.StringReader("and");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "keep", "and the it BIG", "onlyFirstWord", "true", "forceFirstLetter", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "And" });
    }

    /// <summary>
    /// first is forced, but it's not a keep word, either
    /// </summary>
    public virtual void TestCapitalization3()
    {
        System.IO.TextReader reader = new System.IO.StringReader("AnD");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "keep", "and the it BIG", "onlyFirstWord", "true", "forceFirstLetter", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "And" });
    }

    public virtual void TestCapitalization4()
    {
        System.IO.TextReader reader = new System.IO.StringReader("AnD");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "keep", "and the it BIG", "onlyFirstWord", "true", "forceFirstLetter", "false").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "And" });
    }

    public virtual void TestCapitalization5()
    {
        System.IO.TextReader reader = new System.IO.StringReader("big");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "keep", "and the it BIG", "onlyFirstWord", "true", "forceFirstLetter", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Big" });
    }

    public virtual void TestCapitalization6()
    {
        System.IO.TextReader reader = new System.IO.StringReader("BIG");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "keep", "and the it BIG", "onlyFirstWord", "true", "forceFirstLetter", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "BIG" });
    }

    public virtual void TestCapitalization7()
    {
        System.IO.TextReader reader = new System.IO.StringReader("Hello thEre my Name is Ryan");
        TokenStream stream = KeywordMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "keep", "and the it BIG", "onlyFirstWord", "true", "forceFirstLetter", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Hello there my name is ryan" });
    }

    public virtual void TestCapitalization8()
    {
        System.IO.TextReader reader = new System.IO.StringReader("Hello thEre my Name is Ryan");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "keep", "and the it BIG", "onlyFirstWord", "false", "forceFirstLetter", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Hello", "There", "My", "Name", "Is", "Ryan" });
    }

    public virtual void TestCapitalization9()
    {
        System.IO.TextReader reader = new System.IO.StringReader("Hello thEre my Name is Ryan");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "keep", "and the it BIG", "onlyFirstWord", "false", "minWordLength", "3", "forceFirstLetter", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Hello", "There", "my", "Name", "is", "Ryan" });
    }

    public virtual void TestCapitalization10()
    {
        System.IO.TextReader reader = new System.IO.StringReader("McKinley");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "keep", "and the it BIG", "onlyFirstWord", "false", "minWordLength", "3", "forceFirstLetter", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Mckinley" });
    }

    /// <summary>
    /// using "McK" as okPrefix
    /// </summary>
    public virtual void TestCapitalization11()
    {
        System.IO.TextReader reader = new System.IO.StringReader("McKinley");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "keep", "and the it BIG", "onlyFirstWord", "false", "minWordLength", "3", "okPrefix", "McK", "forceFirstLetter", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "McKinley" });
    }

    /// <summary>
    /// test with numbers
    /// </summary>
    public virtual void TestCapitalization12()
    {
        System.IO.TextReader reader = new System.IO.StringReader("1st 2nd third");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "keep", "and the it BIG", "onlyFirstWord", "false", "minWordLength", "3", "okPrefix", "McK", "forceFirstLetter", "false").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "1st", "2nd", "Third" });
    }

    public virtual void TestCapitalization13()
    {
        System.IO.TextReader reader = new System.IO.StringReader("the The the");
        TokenStream stream = KeywordMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "keep", "and the it BIG", "onlyFirstWord", "false", "minWordLength", "3", "okPrefix", "McK", "forceFirstLetter", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "The The the" });
    }

    public virtual void TestKeepIgnoreCase()
    {
        System.IO.TextReader reader = new System.IO.StringReader("kiTTEN");
        TokenStream stream = KeywordMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "keep", "kitten", "keepIgnoreCase", "true", "onlyFirstWord", "true", "forceFirstLetter", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "KiTTEN" });
    }

    public virtual void TestKeepIgnoreCase2()
    {
        System.IO.TextReader reader = new System.IO.StringReader("kiTTEN");
        TokenStream stream = KeywordMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "keep", "kitten", "keepIgnoreCase", "true", "onlyFirstWord", "true", "forceFirstLetter", "false").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "kiTTEN" });
    }

    public virtual void TestKeepIgnoreCase3()
    {
        System.IO.TextReader reader = new System.IO.StringReader("kiTTEN");
        TokenStream stream = KeywordMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "keepIgnoreCase", "true", "onlyFirstWord", "true", "forceFirstLetter", "false").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Kitten" });
    }

    /// <summary>
    /// Test CapitalizationFilterFactory's minWordLength option.
    /// 
    /// <p>This is very weird when combined with ONLY_FIRST_WORD!!!
    /// </summary>
    public virtual void TestMinWordLength()
    {
        System.IO.TextReader reader = new System.IO.StringReader("helo testing");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "onlyFirstWord", "true", "minWordLength", "5").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "helo", "Testing" });
    }

    /// <summary>
    /// Test CapitalizationFilterFactory's maxWordCount option with only words of 1 in each token (it
    /// should do nothing)
    /// </summary>
    public virtual void TestMaxWordCount()
    {
        System.IO.TextReader reader = new System.IO.StringReader("one two three four");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "maxWordCount", "2").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "One", "Two", "Three", "Four" });
    }

    /// <summary>
    /// Test CapitalizationFilterFactory's maxWordCount option when exceeded
    /// </summary>
    public virtual void TestMaxWordCount2()
    {
        System.IO.TextReader reader = new System.IO.StringReader("one two three four");
        TokenStream stream = KeywordMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "maxWordCount", "2").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "one two three four" });
    }

    /// <summary>
    /// Test CapitalizationFilterFactory's maxTokenLength option when exceeded
    /// 
    /// <p>This is weird, it is not really a max, but inclusive (look at 'is')
    /// </summary>
    public virtual void TestMaxTokenLength()
    {
        System.IO.TextReader reader = new System.IO.StringReader("this is a test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "maxTokenLength", "2").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "this", "is", "A", "test" });
    }

    /// <summary>
    /// Test CapitalizationFilterFactory's forceFirstLetter option
    /// </summary>
    public virtual void TestForceFirstLetterWithKeep()
    {
        System.IO.TextReader reader = new System.IO.StringReader("kitten");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Capitalization", "keep", "kitten", "forceFirstLetter", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Kitten" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Capitalization", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }

    /// <summary>
    /// Test that invalid arguments result in exception
    /// </summary>
    public virtual void TestInvalidArguments()
    {
        foreach (string arg in new string[]
        {
            "minWordLength",
            "maxTokenLength",
            "maxWordCount"
        }

        )
        {
            ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
            {
                System.IO.TextReader reader = new System.IO.StringReader("foo foobar super-duper-trooper");
                TokenStream stream = WhitespaceMockTokenizer(reader);
                TokenFilterFactory("Capitalization", "keep", "and the it BIG", "onlyFirstWord", "false", arg, "-3", "okPrefix", "McK", "forceFirstLetter", "true").Create(stream);
            }));
            AssertTrue(expected.GetMessage().Contains(arg + " must be greater than or equal to zero") || expected.GetMessage().Contains(arg + " must be greater than zero"));
        }
    }
}