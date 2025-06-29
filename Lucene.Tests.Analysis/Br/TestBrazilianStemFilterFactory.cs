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

namespace Lucene.Analysis.Br;
public class TestBrazilianStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Ensure the filter actually stems and normalizes text.
    /// </summary>
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("Brasília");
        Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        tokenizer.SetReader(reader);
        TokenStream stream = TokenFilterFactory("BrazilianStem").Create(tokenizer);
        AssertTokenStreamContents(stream, new string[] { "brasil" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("BrazilianStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}