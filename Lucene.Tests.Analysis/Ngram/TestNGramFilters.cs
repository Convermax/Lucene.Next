using Lucene.Analysis;
using Lucene.Analysis.Payloads;
using Lucene.Analysis.Tokenattributes;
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

namespace Lucene.Analysis.Ngram;
public class TestNGramFilters : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Test NGramTokenizerFactory
    /// </summary>
    public virtual void TestNGramTokenizer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("test");
        TokenStream stream = TokenizerFactory("NGram").Create();
        ((Tokenizer)(stream)).SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "t", "te", "e", "es", "s", "st", "t" });
    }

    /// <summary>
    /// Test NGramTokenizerFactory with min and max gram options
    /// </summary>
    public virtual void TestNGramTokenizer2()
    {
        System.IO.TextReader reader = new System.IO.StringReader("test");
        TokenStream stream = TokenizerFactory("NGram", "minGramSize", "2", "maxGramSize", "3").Create();
        ((Tokenizer)(stream)).SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "te", "tes", "es", "est", "st" });
    }

    /// <summary>
    /// Test the NGramFilterFactory with old defaults
    /// </summary>
    public virtual void TestNGramFilter()
    {
        System.IO.TextReader reader = new System.IO.StringReader("test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("NGram", "minGramSize", "1", "maxGramSize", "2").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "t", "te", "e", "es", "s", "st", "t" });
    }

    /// <summary>
    /// Test the NGramFilterFactory with min and max gram options
    /// </summary>
    public virtual void TestNGramFilter2()
    {
        System.IO.TextReader reader = new System.IO.StringReader("test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("NGram", "minGramSize", "2", "maxGramSize", "3").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "te", "tes", "es", "est", "st" });
    }

    /// <summary>
    /// Test the NGramFilterFactory with preserve option
    /// </summary>
    public virtual void TestNGramFilter3()
    {
        System.IO.TextReader reader = new System.IO.StringReader("test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("NGram", "minGramSize", "2", "maxGramSize", "3", "preserveOriginal", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "te", "tes", "es", "est", "st", "test" });
    }

    /// <summary>
    /// Test NGramFilterFactory on tokens with payloads
    /// </summary>
    public virtual void TestNGramFilterPayload()
    {
        System.IO.TextReader reader = new System.IO.StringReader("test|0.1");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("DelimitedPayload", "encoder", "float").Create(stream);
        stream = TokenFilterFactory("NGram", "minGramSize", "1", "maxGramSize", "2").Create(stream);
        stream.Reset();
        while (stream.IncrementToken())
        {
            PayloadAttribute payAttr = stream.GetAttribute<PayloadAttribute>(typeof(PayloadAttribute));
            AssertNotNull(payAttr);
            BytesRef payData = payAttr.GetPayload();
            AssertNotNull(payData);
            float payFloat = PayloadHelper.DecodeFloat(payData.bytes);
            AssertEquals(0.1F, payFloat, 0.0F);
        }

        stream.End();
        stream.Dispose();
    }

    /// <summary>
    /// Test EdgeNGramTokenizerFactory
    /// </summary>
    public virtual void TestEdgeNGramTokenizer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("test");
        TokenStream stream = TokenizerFactory("EdgeNGram").Create();
        ((Tokenizer)(stream)).SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "t" });
    }

    /// <summary>
    /// Test EdgeNGramTokenizerFactory with min and max gram size
    /// </summary>
    public virtual void TestEdgeNGramTokenizer2()
    {
        System.IO.TextReader reader = new System.IO.StringReader("test");
        TokenStream stream = TokenizerFactory("EdgeNGram", "minGramSize", "1", "maxGramSize", "2").Create();
        ((Tokenizer)(stream)).SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "t", "te" });
    }

    /// <summary>
    /// Test EdgeNGramFilterFactory with old defaults
    /// </summary>
    public virtual void TestEdgeNGramFilter()
    {
        System.IO.TextReader reader = new System.IO.StringReader("test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("EdgeNGram", "minGramSize", "1", "maxGramSize", "1").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "t" });
    }

    /// <summary>
    /// Test EdgeNGramFilterFactory with min and max gram size
    /// </summary>
    public virtual void TestEdgeNGramFilter2()
    {
        System.IO.TextReader reader = new System.IO.StringReader("test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("EdgeNGram", "minGramSize", "1", "maxGramSize", "2").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "t", "te" });
    }

    /// <summary>
    /// Test EdgeNGramFilterFactory with preserve option
    /// </summary>
    public virtual void TestEdgeNGramFilter3()
    {
        System.IO.TextReader reader = new System.IO.StringReader("test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("EdgeNGram", "minGramSize", "1", "maxGramSize", "2", "preserveOriginal", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "t", "te", "test" });
    }

    /// <summary>
    /// Test EdgeNGramFilterFactory on tokens with payloads
    /// </summary>
    public virtual void TestEdgeNGramFilterPayload()
    {
        System.IO.TextReader reader = new System.IO.StringReader("test|0.1");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("DelimitedPayload", "encoder", "float").Create(stream);
        stream = TokenFilterFactory("EdgeNGram", "minGramSize", "1", "maxGramSize", "2").Create(stream);
        stream.Reset();
        while (stream.IncrementToken())
        {
            PayloadAttribute payAttr = stream.GetAttribute<PayloadAttribute>(typeof(PayloadAttribute));
            AssertNotNull(payAttr);
            BytesRef payData = payAttr.GetPayload();
            AssertNotNull(payData);
            float payFloat = PayloadHelper.DecodeFloat(payData.bytes);
            AssertEquals(0.1F, payFloat, 0.0F);
        }

        stream.End();
        stream.Dispose();
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = null;
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenizerFactory("NGram", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenizerFactory("EdgeNGram", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("NGram", "minGramSize", "2", "maxGramSize", "5", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("EdgeNGram", "minGramSize", "2", "maxGramSize", "5", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}