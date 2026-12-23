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
public class TestRemoveDuplicatesTokenFilterFactory : BaseTokenStreamFactoryTestCase
{
    public static Token Tok(int pos, string t, int start, int end)
    {
        Token tok = new Token(t, start, end);
        tok.SetPositionIncrement(pos);
        return tok;
    }

    public virtual void TestDups(string expected, params Token[] tokens)
    {
        TokenStream stream = new CannedTokenStream(tokens);
        stream = TokenFilterFactory("RemoveDuplicates").Create(stream);
        AssertTokenStreamContents(stream, expected.SplitRegex("\\s"));
    }

    public virtual void TestSimpleDups()
    {
        TestDups("A B C D E", Tok(1, "A", 0, 4), Tok(1, "B", 5, 10), Tok(0, "B", 11, 15), Tok(1, "C", 16, 20), Tok(0, "D", 16, 20), Tok(1, "E", 21, 25));
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("RemoveDuplicates", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}