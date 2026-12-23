using Lucene.Analysis;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
using Snowball;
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

namespace Lucene.Analysis.Snowball;
public class TestSnowballPorterFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void Test()
    {
        string text = "The fledgling banks were counting on a big boom in banking";
        EnglishStemmer stemmer = new EnglishStemmer();
        string[] test = text.SplitRegex("\\s");
        string[] gold = new string[test.Length];
        for (int i = 0; i < test.Length; i++)
        {
            stemmer.Current = (test[i]);
            stemmer.Stem();
            gold[i] = stemmer.Current;
        }

        System.IO.TextReader reader = new System.IO.StringReader(text);
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("SnowballPorter", "language", "English").Create(stream);
        AssertTokenStreamContents(stream, gold);
    }

    /// <summary>
    /// Test the protected words mechanism of SnowballPorterFilterFactory
    /// </summary>
    public virtual void TestProtected()
    {
        System.IO.TextReader reader = new System.IO.StringReader("ridding of some stemming");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("SnowballPorter", Version.LATEST, new StringMockResourceLoader("ridding"), "protected", "protwords.txt", "language", "English").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "ridding", "of", "some", "stem" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("SnowballPorter", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}