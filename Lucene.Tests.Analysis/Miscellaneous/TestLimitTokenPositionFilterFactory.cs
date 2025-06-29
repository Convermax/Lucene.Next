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
public class TestLimitTokenPositionFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestMaxPosition1()
    {
        foreach (bool consumeAll in new bool[]
        {
            true,
            false
        }

        )
        {
            System.IO.TextReader reader = new System.IO.StringReader("A1 B2 C3 D4 E5 F6");
            MockTokenizer tokenizer = WhitespaceMockTokenizer(reader);
            // if we are consuming all tokens, we can use the checks, otherwise we can't
            tokenizer.SetEnableChecks(consumeAll);
            TokenStream stream = tokenizer;
            stream = TokenFilterFactory("LimitTokenPosition", LimitTokenPositionFilterFactory.MAX_TOKEN_POSITION_KEY, "1", LimitTokenPositionFilterFactory.CONSUME_ALL_TOKENS_KEY, Convert.ToString(consumeAll)).Create(stream);
            AssertTokenStreamContents(stream, new string[] { "A1" });
        }
    }

    public virtual void TestMissingParam()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("LimitTokenPosition");
        }));
        AssertTrue("exception doesn't mention param: " + expected.GetMessage(), 0 < expected.GetMessage().IndexOf(LimitTokenPositionFilterFactory.MAX_TOKEN_POSITION_KEY));
    }

    public virtual void TestMaxPosition1WithShingles()
    {
        foreach (bool consumeAll in new bool[]
        {
            true,
            false
        }

        )
        {
            System.IO.TextReader reader = new System.IO.StringReader("one two three four five");
            MockTokenizer tokenizer = WhitespaceMockTokenizer(reader);
            // if we are consuming all tokens, we can use the checks, otherwise we can't
            tokenizer.SetEnableChecks(consumeAll);
            TokenStream stream = tokenizer;
            stream = TokenFilterFactory("Shingle", "minShingleSize", "2", "maxShingleSize", "3", "outputUnigrams", "true").Create(stream);
            stream = TokenFilterFactory("LimitTokenPosition", LimitTokenPositionFilterFactory.MAX_TOKEN_POSITION_KEY, "1", LimitTokenPositionFilterFactory.CONSUME_ALL_TOKENS_KEY, Convert.ToString(consumeAll)).Create(stream);
            AssertTokenStreamContents(stream, new string[] { "one", "one two", "one two three" });
        }
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("LimitTokenPosition", "maxTokenPosition", "3", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}