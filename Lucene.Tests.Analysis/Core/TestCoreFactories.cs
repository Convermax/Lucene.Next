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

namespace Lucene.Analysis.Core;
public class TestCoreFactories : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Test KeywordTokenizerFactory
    /// </summary>
    public virtual void TestKeywordTokenizer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("What's this thing do?");
        Tokenizer stream = TokenizerFactory("Keyword").Create();
        stream.SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "What's this thing do?" });
    }

    /// <summary>
    /// Test WhitespaceTokenizerFactory
    /// </summary>
    public virtual void TestWhitespaceTokenizer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("What's this thing do?");
        Tokenizer stream = TokenizerFactory("Whitespace").Create(NewAttributeFactory());
        stream.SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "What's", "this", "thing", "do?" });
    }

    /// <summary>
    /// Test LetterTokenizerFactory
    /// </summary>
    public virtual void TestLetterTokenizer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("What's this thing do?");
        Tokenizer stream = TokenizerFactory("Letter").Create(NewAttributeFactory());
        stream.SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "What", "s", "this", "thing", "do" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenizerFactory("Whitespace", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenizerFactory("Letter", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}