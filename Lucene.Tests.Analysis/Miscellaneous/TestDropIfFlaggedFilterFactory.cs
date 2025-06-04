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
public class TestDropIfFlaggedFilterFactory : BaseTokenStreamFactoryTestCase
{
    private static readonly Token[] TOKENS = new[]
    {
        Token("foo", 1, 0, 2),
        Token("bar", 3, 4, 6)
    };
    public virtual void TestFactory()
    {
        TokenStream stream = new CannedTokenStream(TOKENS);
        TokenFilterFactory tokenFilterFactory = TokenFilterFactory("dropIfFlagged", "flags", "2");
        stream = tokenFilterFactory.Create(stream);
        AssertTokenStreamContents(stream, new string[] { "foo" }, null, null, new string[] { "word" }, new int[] { 1 });
    }

    private static Token Token(string term, int flags, int soff, int eoff)
    {
        Token token = new Token();
        token.SetEmpty();
        token.Append(term);
        token.SetFlags(flags);
        token.SetOffset(soff, eoff);
        return token;
    }
}