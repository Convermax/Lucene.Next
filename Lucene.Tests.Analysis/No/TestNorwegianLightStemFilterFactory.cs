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

namespace Lucene.Analysis.No;
public class TestNorwegianLightStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("epler eple");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("NorwegianLightStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "epl", "epl" });
    }

    /// <summary>
    /// Test stemming with variant set explicitly to Bokmål
    /// </summary>
    public virtual void TestBokmaalStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("epler eple");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("NorwegianLightStem", "variant", "nb").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "epl", "epl" });
    }

    /// <summary>
    /// Test stemming with variant set explicitly to Nynorsk
    /// </summary>
    public virtual void TestNynorskStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("gutar gutane");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("NorwegianLightStem", "variant", "nn").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "gut", "gut" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("NorwegianLightStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}