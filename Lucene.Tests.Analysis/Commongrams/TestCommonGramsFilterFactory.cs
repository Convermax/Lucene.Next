using Lucene.Analysis;
using Lucene.Tests.Analysis;
using Lucene.Util;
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
using Version = Lucene.Util.Version;

namespace Lucene.Analysis.Commongrams;
public class TestCommonGramsFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestInform()
    {
        ResourceLoader loader = new ClasspathResourceLoader(GetType());
        AssertTrue("loader is null and it shouldn't be", loader != null);
        CommonGramsFilterFactory factory = (CommonGramsFilterFactory)(TokenFilterFactory("CommonGrams", Version.LATEST, loader, "words", "common-1.txt", "ignoreCase", "true"));
        CharArraySet words = factory.GetCommonWords();
        AssertTrue("words is null and it shouldn't be", words != null);
        AssertTrue("words Size: " + words.Count() + " is not: " + 2, words.Count() == 2);
        AssertTrue(factory.IsIgnoreCase() + " does not equal: " + true, factory.IsIgnoreCase() == true);
        factory = (CommonGramsFilterFactory)(TokenFilterFactory("CommonGrams", Version.LATEST, loader, "words", "common-1.txt, common-2.txt", "ignoreCase", "true"));
        words = factory.GetCommonWords();
        AssertTrue("words is null and it shouldn't be", words != null);
        AssertTrue("words Size: " + words.Count() + " is not: " + 4, words.Count() == 4);
        AssertTrue(factory.IsIgnoreCase() + " does not equal: " + true, factory.IsIgnoreCase() == true);
        factory = (CommonGramsFilterFactory)(TokenFilterFactory("CommonGrams", Version.LATEST, loader, "words", "common-snowball.txt", "format", "snowball", "ignoreCase", "true"));
        words = factory.GetCommonWords();
        AssertEquals(8, words.Count);
        AssertTrue(words.Contains("he"));
        AssertTrue(words.Contains("him"));
        AssertTrue(words.Contains("his"));
        AssertTrue(words.Contains("himself"));
        AssertTrue(words.Contains("she"));
        AssertTrue(words.Contains("her"));
        AssertTrue(words.Contains("hers"));
        AssertTrue(words.Contains("herself"));
    }

    /// <summary>
    /// If no words are provided, then a set of english default stopwords is used.
    /// </summary>
    public virtual void TestDefaults()
    {
        CommonGramsFilterFactory factory = (CommonGramsFilterFactory)(TokenFilterFactory("CommonGrams"));
        CharArraySet words = factory.GetCommonWords();
        AssertTrue("words is null and it shouldn't be", words != null);
        AssertTrue(words.Contains("the"));
        Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        tokenizer.SetReader(new System.IO.StringReader("testing the factory"));
        TokenStream stream = factory.Create(tokenizer);
        AssertTokenStreamContents(stream, new string[] { "testing", "testing_the", "the", "the_factory", "factory" });
    }

    /// <summary>
    /// Test that ignoreCase flag is honored when no words are provided and default stopwords are used.
    /// </summary>
    public virtual void TestIgnoreCase()
    {
        ResourceLoader loader = new ClasspathResourceLoader(GetType());
        CommonGramsFilterFactory factory = (CommonGramsFilterFactory)(TokenFilterFactory("CommonGrams", Version.LATEST, loader, "ignoreCase", "true"));
        CharArraySet words = factory.GetCommonWords();
        AssertTrue("words is null and it shouldn't be", words != null);
        AssertTrue(words.Contains("the"));
        AssertTrue(words.Contains("The"));
        Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        tokenizer.SetReader(new System.IO.StringReader("testing The factory"));
        TokenStream stream = factory.Create(tokenizer);
        AssertTokenStreamContents(stream, new string[] { "testing", "testing_The", "The", "The_factory", "factory" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("CommonGrams", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
