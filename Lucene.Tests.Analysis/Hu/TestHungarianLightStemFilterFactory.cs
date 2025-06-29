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

namespace Lucene.Analysis.Hu;
public class TestHungarianLightStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("házakat");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("HungarianLightStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "haz" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("HungarianLightStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}