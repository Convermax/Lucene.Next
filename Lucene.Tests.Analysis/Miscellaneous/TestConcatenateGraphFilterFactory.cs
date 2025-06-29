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
public class TestConcatenateGraphFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void Test()
    {
        foreach (bool consumeAll in new bool[]
        {
            true,
            false
        }

        )
        {
            string input = "A1 B2 A1 D4 C3";
            System.IO.TextReader reader = new System.IO.StringReader(input);
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            tokenizer.SetReader(reader);
            tokenizer.SetEnableChecks(consumeAll);
            TokenStream stream = tokenizer;
            stream = TokenFilterFactory("ConcatenateGraph", "tokenSeparator", "\u001f").Create(stream);
            AssertTokenStreamContents(stream, new string[] { input.Replace(' ', (char)(ConcatenateGraphFilter.SEP_LABEL)) });
        }
    }

    public virtual void TestEmptyTokenSeparator()
    {
        string input = "A1 B2 A1 D4 C3";
        string output = "A1A1D4C3";
        System.IO.TextReader reader = new System.IO.StringReader(input);
        MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        tokenizer.SetReader(reader);
        TokenStream stream = tokenizer;
        stream = new StopFilter(stream, StopFilter.MakeStopSet("B2"));
        stream = TokenFilterFactory("ConcatenateGraph", "tokenSeparator", "").Create(stream);
        AssertTokenStreamContents(stream, new string[] { output });
    }

    public virtual void TestPreservePositionIncrements()
    {
        string input = "A1 B2 A1 D4 C3";
        string output = "A1 A1 D4 C3";
        System.IO.TextReader reader = new System.IO.StringReader(input);
        MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        tokenizer.SetReader(reader);
        TokenStream stream = tokenizer;
        stream = new StopFilter(stream, StopFilter.MakeStopSet("B2"));
        stream = TokenFilterFactory("ConcatenateGraph", "tokenSeparator", "\u001f", "preservePositionIncrements", "false").Create(stream);
        AssertTokenStreamContents(stream, new string[] { output.Replace(' ', (char)(ConcatenateGraphFilter.SEP_LABEL)) });
    }

    public virtual void TestRequired()
    {
        // no params are required
        TokenFilterFactory("ConcatenateGraph");
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => TokenFilterFactory("ConcatenateGraph", "bogusArg", "bogusValue")));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }

    public virtual void TestSeparator()
    {
        string input = "A B C D E F J H";
        string output = "B-C-F-H";
        System.IO.TextReader reader = new System.IO.StringReader(input);
        MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        tokenizer.SetReader(reader);
        TokenStream stream = tokenizer;
        stream = new StopFilter(stream, StopFilter.MakeStopSet("A", "D", "E", "J"));
        stream = TokenFilterFactory("ConcatenateGraph", "tokenSeparator", "-", "preservePositionIncrements", "false").Create(stream);
        AssertTokenStreamContents(stream, new string[] { output });
    }
}