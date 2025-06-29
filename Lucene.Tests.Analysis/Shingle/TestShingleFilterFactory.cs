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

namespace Lucene.Analysis.Shingle;
public class TestShingleFilterFactory : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Test the defaults
    /// </summary>
    public virtual void TestDefaults()
    {
        System.IO.TextReader reader = new System.IO.StringReader("this is a test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Shingle").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "this", "this is", "is", "is a", "a", "a test", "test" });
    }

    /// <summary>
    /// Test with unigrams disabled
    /// </summary>
    public virtual void TestNoUnigrams()
    {
        System.IO.TextReader reader = new System.IO.StringReader("this is a test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Shingle", "outputUnigrams", "false").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "this is", "is a", "a test" });
    }

    /// <summary>
    /// Test with a higher max shingle size
    /// </summary>
    public virtual void TestMaxShingleSize()
    {
        System.IO.TextReader reader = new System.IO.StringReader("this is a test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Shingle", "maxShingleSize", "3").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "this", "this is", "this is a", "is", "is a", "is a test", "a", "a test", "test" });
    }

    /// <summary>
    /// Test with higher min (and max) shingle size
    /// </summary>
    public virtual void TestMinShingleSize()
    {
        System.IO.TextReader reader = new System.IO.StringReader("this is a test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Shingle", "minShingleSize", "3", "maxShingleSize", "4").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "this", "this is a", "this is a test", "is", "is a test", "a", "test" });
    }

    /// <summary>
    /// Test with higher min (and max) shingle size and with unigrams disabled
    /// </summary>
    public virtual void TestMinShingleSizeNoUnigrams()
    {
        System.IO.TextReader reader = new System.IO.StringReader("this is a test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Shingle", "minShingleSize", "3", "maxShingleSize", "4", "outputUnigrams", "false").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "this is a", "this is a test", "is a test" });
    }

    /// <summary>
    /// Test with higher same min and max shingle size
    /// </summary>
    public virtual void TestEqualMinAndMaxShingleSize()
    {
        System.IO.TextReader reader = new System.IO.StringReader("this is a test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Shingle", "minShingleSize", "3", "maxShingleSize", "3").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "this", "this is a", "is", "is a test", "a", "test" });
    }

    /// <summary>
    /// Test with higher same min and max shingle size and with unigrams disabled
    /// </summary>
    public virtual void TestEqualMinAndMaxShingleSizeNoUnigrams()
    {
        System.IO.TextReader reader = new System.IO.StringReader("this is a test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Shingle", "minShingleSize", "3", "maxShingleSize", "3", "outputUnigrams", "false").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "this is a", "is a test" });
    }

    /// <summary>
    /// Test with a non-default token separator
    /// </summary>
    public virtual void TestTokenSeparator()
    {
        System.IO.TextReader reader = new System.IO.StringReader("this is a test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Shingle", "tokenSeparator", "=BLAH=").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "this", "this=BLAH=is", "is", "is=BLAH=a", "a", "a=BLAH=test", "test" });
    }

    /// <summary>
    /// Test with a non-default token separator and with unigrams disabled
    /// </summary>
    public virtual void TestTokenSeparatorNoUnigrams()
    {
        System.IO.TextReader reader = new System.IO.StringReader("this is a test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Shingle", "tokenSeparator", "=BLAH=", "outputUnigrams", "false").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "this=BLAH=is", "is=BLAH=a", "a=BLAH=test" });
    }

    /// <summary>
    /// Test with an empty token separator
    /// </summary>
    public virtual void TestEmptyTokenSeparator()
    {
        System.IO.TextReader reader = new System.IO.StringReader("this is a test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Shingle", "tokenSeparator", "").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "this", "thisis", "is", "isa", "a", "atest", "test" });
    }

    /// <summary>
    /// Test with higher min (and max) shingle size and with a non-default token separator
    /// </summary>
    public virtual void TestMinShingleSizeAndTokenSeparator()
    {
        System.IO.TextReader reader = new System.IO.StringReader("this is a test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Shingle", "minShingleSize", "3", "maxShingleSize", "4", "tokenSeparator", "=BLAH=").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "this", "this=BLAH=is=BLAH=a", "this=BLAH=is=BLAH=a=BLAH=test", "is", "is=BLAH=a=BLAH=test", "a", "test" });
    }

    /// <summary>
    /// Test with higher min (and max) shingle size and with a non-default token separator and with
    /// unigrams disabled
    /// </summary>
    public virtual void TestMinShingleSizeAndTokenSeparatorNoUnigrams()
    {
        System.IO.TextReader reader = new System.IO.StringReader("this is a test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Shingle", "minShingleSize", "3", "maxShingleSize", "4", "tokenSeparator", "=BLAH=", "outputUnigrams", "false").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "this=BLAH=is=BLAH=a", "this=BLAH=is=BLAH=a=BLAH=test", "is=BLAH=a=BLAH=test" });
    }

    /// <summary>
    /// Test with unigrams disabled except when there are no shingles, with a single input token. Using
    /// default min/max shingle sizes: 2/2. No shingles will be created, since there are fewer input
    /// tokens than min shingle size. However, because outputUnigramsIfNoShingles is set to true, even
    /// though outputUnigrams is set to false, one unigram should be output.
    /// </summary>
    public virtual void TestOutputUnigramsIfNoShingles()
    {
        System.IO.TextReader reader = new System.IO.StringReader("test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Shingle", "outputUnigrams", "false", "outputUnigramsIfNoShingles", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "test" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Shingle", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}