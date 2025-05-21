using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Tests.Analysis;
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

namespace Org.Apache.Lucene.Analysis.Standard;
public class TestStandardFactories : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Test StandardTokenizerFactory
    /// </summary>
    public virtual void TestStandardTokenizer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("Whát's this thing do?");
        Tokenizer stream = TokenizerFactory("Standard").Create(NewAttributeFactory());
        stream.SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "Whát's", "this", "thing", "do" });
    }

    public virtual void TestStandardTokenizerMaxTokenLength()
    {
        StringBuilder builder = new StringBuilder();
        for (int i = 0; i < 100; ++i)
        {
            // 7 * 100 = 700 char "word"
            builder.Append("abcdefg");
        }

        string longWord = builder.ToString();
        string content = "one two three " + longWord + " four five six";
        System.IO.TextReader reader = new System.IO.StringReader(content);
        Tokenizer stream = TokenizerFactory("Standard", "maxTokenLength", "1000").Create(NewAttributeFactory());
        stream.SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "one", "two", "three", longWord, "four", "five", "six" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            TokenizerFactory("Standard", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}