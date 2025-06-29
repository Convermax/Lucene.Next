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

namespace Lucene.Analysis.Tr;
public class TestApostropheFilterFactory : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Ensure the filter actually removes characters after an apostrophe.
    /// </summary>
    public virtual void TestApostrophes()
    {
        System.IO.TextReader reader = new System.IO.StringReader("Türkiye'de 2003'te Van Gölü'nü gördüm");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("Apostrophe").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Türkiye", "2003", "Van", "Gölü", "gördüm" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Apostrophe", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameter(s):"));
    }
}