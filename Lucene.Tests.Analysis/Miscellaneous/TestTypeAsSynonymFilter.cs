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
public class TestTypeAsSynonymFilter : BaseTokenStreamTestCase
{
    /// <summary>
    /// Test the straight forward case with the simplest constructor. Simply converts every type to a
    /// synonym. Typically one wants to also set an ignore list containing "word" unless that default
    /// value is removed by prior analysis.
    /// </summary>
    public virtual void TestSimple()
    {
        Token token = new Token("foo", 0, 2);
        token.SetType("bar");
        Token token2 = new Token("foo", 4, 6);
        token2.SetFlags(5);
        TokenStream ts = new CannedTokenStream(token, token2);
        ts = new TypeAsSynonymFilter(ts);
        // "word" is the default type!
        AssertTokenStreamContents(ts, new string[] { "foo", "bar", "foo", "word" }, new int[] { 0, 0, 4, 4 }, new int[] { 2, 2, 6, 6 }, null, new int[] { 1, 0, 1, 0 }, null, null, null, null, false, null, new int[] { 0, 0, 5, 5 });
    }

    /// <summary>
    /// Tests that we can add a prefix to the synonym (for example, to keep it from ever matching user
    /// input directly), and test that we can ignore a list of type values we don't wish to turn into
    /// synonyms.
    /// </summary>
    public virtual void TestWithPrefixAndIgnore()
    {
        Token[] tokens = new Token[]
        {
            new Token("foo", 1, 3),
            new Token("foo", 5, 7),
            new Token("foo", 9, 11)
        };
        tokens[0].SetType("bar");
        tokens[2].SetType("ignoreme");
        TokenStream ts = new CannedTokenStream(tokens);
        ts = new TypeAsSynonymFilter(ts, "pfx_", Set.Of("word", "ignoreme"), 0);
        AssertTokenStreamContents(ts, new string[] { "foo", "pfx_bar", "foo", "foo" }, new int[] { 1, 1, 5, 9 }, new int[] { 3, 3, 7, 11 }, new int[] { 1, 0, 1, 1 });
    }

    /// <summary>
    /// Analysis chains that make use of flags may or may not want flags transferred to the synonym to
    /// be created. This tests the mask that can be used to control which flag bits are transferred.
    /// </summary>
    public virtual void TestFlagMask()
    {
        Token token = new Token("foo", 0, 2);
        token.SetType("bar");
        token.SetFlags(7);
        Token token2 = new Token("foo", 4, 6);
        TokenStream ts = new CannedTokenStream(token, token2);
        ts = new TypeAsSynonymFilter(ts, "", Collections.EmptySet<string>(), 5);
        // "word" is the default type!
        AssertTokenStreamContents(ts, new string[] { "foo", "bar", "foo", "word" }, new int[] { 0, 0, 4, 4 }, new int[] { 2, 2, 6, 6 }, null, null, null, null, null, null, false, null, new int[] { 7, 5, 0, 0 });
    }
}