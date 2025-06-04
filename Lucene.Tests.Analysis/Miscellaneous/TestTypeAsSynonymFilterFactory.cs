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
public class TestTypeAsSynonymFilterFactory : BaseTokenStreamFactoryTestCase
{
    private static readonly Token[] TOKENS = new[]
    {
        Token("Visit", "<ALPHANUM>"),
        Token("example.com", "<URL>")
    };
    public virtual void TestBasic()
    {
        TokenStream stream = new CannedTokenStream(TOKENS);
        stream = TokenFilterFactory("TypeAsSynonym").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Visit", "<ALPHANUM>", "example.com", "<URL>" }, null, null, new string[] { "<ALPHANUM>", "<ALPHANUM>", "<URL>", "<URL>" }, new int[] { 1, 0, 1, 0 });
    }

    public virtual void TestPrefix()
    {
        TokenStream stream = new CannedTokenStream(TOKENS);
        stream = TokenFilterFactory("TypeAsSynonym", "prefix", "_type_").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Visit", "_type_<ALPHANUM>", "example.com", "_type_<URL>" }, null, null, new string[] { "<ALPHANUM>", "<ALPHANUM>", "<URL>", "<URL>" }, new int[] { 1, 0, 1, 0 });
    }

    public virtual void TestIgnore()
    {
        TokenStream stream = new CannedTokenStream(TOKENS);
        stream = TokenFilterFactory("typeAsSynonym", "prefix", "_type_", "ignore", "<ALPHANUM>").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Visit", "example.com", "_type_<URL>" }, null, null, new string[] { "<ALPHANUM>", "<URL>", "<URL>" }, new int[] { 1, 1, 0 });
    }

    private static Token Token(string term, string type)
    {
        Token token = new Token();
        token.SetEmpty();
        token.Append(term);
        token.SetType(type);
        return token;
    }
}