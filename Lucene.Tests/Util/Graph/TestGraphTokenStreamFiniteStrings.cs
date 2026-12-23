using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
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

namespace Lucene.Util.Graph;
public class TestGraphTokenStreamFiniteStrings : LuceneTestCase
{
    private static Token Token(string term, int posInc, int posLength)
    {
        Token t = new Token(term, 0, term.Length);
        t.SetPositionIncrement(posInc);
        t.SetPositionLength(posLength);
        return t;
    }

    private void AssertTokenStream(TokenStream ts, string[] terms, int[] increments)
    {
        // verify no nulls and arrays same length
        AssertNotNull(ts);
        AssertNotNull(terms);
        AssertNotNull(increments);
        AssertEquals(terms.Length, increments.Length);
        CharTermAttribute termAtt = ts.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        PositionIncrementAttribute incrAtt = ts.GetAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        PositionLengthAttribute lenAtt = ts.GetAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
        int offset = 0;
        while (ts.IncrementToken())
        {
            // verify term and increment
            if (Asserts.Enabled && !(offset < terms.Length))
                throw new InvalidOperationException("offset<terms.length");
            AssertEquals(terms[offset], termAtt.ToString());
            AssertEquals(increments[offset], incrAtt.GetPositionIncrement());
            // we always output linear token streams
            AssertEquals(1, lenAtt.GetPositionLength());
            offset++;
        }

        // make sure we processed all items
        AssertEquals(offset, terms.Length);
    }

    public virtual void TestIllegalState()
    {
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            TokenStream ts = new CannedTokenStream(Token("a", 0, 1), Token("b", 1, 1));
            new GraphTokenStreamFiniteStrings(ts).GetFiniteStrings();
        }));
    }

    public virtual void TestEmpty()
    {
        TokenStream ts = new CannedTokenStream();
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(ts);
        IEnumerator<TokenStream> it = graph.GetFiniteStrings();
        AssertFalse(it.MoveNext());
        AssertArrayEquals(new int[0], graph.ArticulationPoints());
    }

    public virtual void TestSingleGraph()
    {
        TokenStream ts = new CannedTokenStream(Token("fast", 1, 1), Token("wi", 1, 1), Token("wifi", 0, 2), Token("fi", 1, 1), Token("network", 1, 1));
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(ts);
        IEnumerator<TokenStream> it = graph.GetFiniteStrings();
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast", "wi", "fi", "network" }, new int[] { 1, 1, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast", "wifi", "network" }, new int[] { 1, 1, 1 });
        AssertFalse(it.MoveNext());
        int[] points = graph.ArticulationPoints();
        AssertArrayEquals(points, new int[] { 1, 3 });
        AssertFalse(graph.HasSidePath(0));
        it = graph.GetFiniteStrings(0, 1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        Term[] terms = graph.GetTerms("field", 0);
        AssertArrayEquals(terms, new Term[] { new Term("field", "fast") });
        AssertTrue(graph.HasSidePath(1));
        it = graph.GetFiniteStrings(1, 3);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "wi", "fi" }, new int[] { 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "wifi" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        AssertFalse(graph.HasSidePath(3));
        it = graph.GetFiniteStrings(3, -1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "network" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        terms = graph.GetTerms("field", 3);
        AssertArrayEquals(terms, new Term[] { new Term("field", "network") });
    }

    public virtual void TestSingleGraphWithGap()
    {
        // "hey the fast wifi network", where "the" removed
        TokenStream ts = new CannedTokenStream(Token("hey", 1, 1), Token("fast", 2, 1), Token("wi", 1, 1), Token("wifi", 0, 2), Token("fi", 1, 1), Token("network", 1, 1));
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(ts);
        IEnumerator<TokenStream> it = graph.GetFiniteStrings();
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "hey", "fast", "wi", "fi", "network" }, new int[] { 1, 2, 1, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "hey", "fast", "wifi", "network" }, new int[] { 1, 2, 1, 1 });
        AssertFalse(it.MoveNext());
        int[] points = graph.ArticulationPoints();
        AssertArrayEquals(points, new int[] { 1, 2, 4 });
        AssertFalse(graph.HasSidePath(0));
        it = graph.GetFiniteStrings(0, 1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "hey" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        Term[] terms = graph.GetTerms("field", 0);
        AssertArrayEquals(terms, new Term[] { new Term("field", "hey") });
        AssertFalse(graph.HasSidePath(1));
        it = graph.GetFiniteStrings(1, 2);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast" }, new int[] { 2 });
        AssertFalse(it.MoveNext());
        terms = graph.GetTerms("field", 1);
        AssertArrayEquals(terms, new Term[] { new Term("field", "fast") });
        AssertTrue(graph.HasSidePath(2));
        it = graph.GetFiniteStrings(2, 4);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "wi", "fi" }, new int[] { 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "wifi" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        AssertFalse(graph.HasSidePath(4));
        it = graph.GetFiniteStrings(4, -1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "network" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        terms = graph.GetTerms("field", 4);
        AssertArrayEquals(terms, new Term[] { new Term("field", "network") });
    }

    public virtual void TestGraphAndGapSameToken()
    {
        TokenStream ts = new CannedTokenStream(Token("fast", 1, 1), Token("wi", 2, 1), Token("wifi", 0, 2), Token("fi", 1, 1), Token("network", 1, 1));
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(ts);
        IEnumerator<TokenStream> it = graph.GetFiniteStrings();
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast", "wi", "fi", "network" }, new int[] { 1, 2, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast", "wifi", "network" }, new int[] { 1, 2, 1 });
        AssertFalse(it.MoveNext());
        int[] points = graph.ArticulationPoints();
        AssertArrayEquals(points, new int[] { 1, 3 });
        AssertFalse(graph.HasSidePath(0));
        it = graph.GetFiniteStrings(0, 1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        Term[] terms = graph.GetTerms("field", 0);
        AssertArrayEquals(terms, new Term[] { new Term("field", "fast") });
        AssertTrue(graph.HasSidePath(1));
        it = graph.GetFiniteStrings(1, 3);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "wi", "fi" }, new int[] { 2, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "wifi" }, new int[] { 2 });
        AssertFalse(it.MoveNext());
        AssertFalse(graph.HasSidePath(3));
        it = graph.GetFiniteStrings(3, -1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "network" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        terms = graph.GetTerms("field", 3);
        AssertArrayEquals(terms, new Term[] { new Term("field", "network") });
    }

    public virtual void TestGraphAndGapSameTokenTerm()
    {
        TokenStream ts = new CannedTokenStream(Token("a", 1, 1), Token("b", 1, 1), Token("c", 2, 1), Token("a", 0, 2), Token("d", 1, 1));
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(ts);
        IEnumerator<TokenStream> it = graph.GetFiniteStrings();
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "a", "b", "c", "d" }, new int[] { 1, 1, 2, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "a", "b", "a" }, new int[] { 1, 1, 2 });
        AssertFalse(it.MoveNext());
        int[] points = graph.ArticulationPoints();
        AssertArrayEquals(points, new int[] { 1, 2 });
        AssertFalse(graph.HasSidePath(0));
        it = graph.GetFiniteStrings(0, 1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "a" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        Term[] terms = graph.GetTerms("field", 0);
        AssertArrayEquals(terms, new Term[] { new Term("field", "a") });
        AssertFalse(graph.HasSidePath(1));
        it = graph.GetFiniteStrings(1, 2);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "b" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        terms = graph.GetTerms("field", 1);
        AssertArrayEquals(terms, new Term[] { new Term("field", "b") });
        AssertTrue(graph.HasSidePath(2));
        it = graph.GetFiniteStrings(2, -1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "c", "d" }, new int[] { 2, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "a" }, new int[] { 2 });
        AssertFalse(it.MoveNext());
    }

    public virtual void TestStackedGraph()
    {
        TokenStream ts = new CannedTokenStream(Token("fast", 1, 1), Token("wi", 1, 1), Token("wifi", 0, 2), Token("wireless", 0, 2), Token("fi", 1, 1), Token("network", 1, 1));
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(ts);
        IEnumerator<TokenStream> it = graph.GetFiniteStrings();
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast", "wi", "fi", "network" }, new int[] { 1, 1, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast", "wifi", "network" }, new int[] { 1, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast", "wireless", "network" }, new int[] { 1, 1, 1 });
        AssertFalse(it.MoveNext());
        int[] points = graph.ArticulationPoints();
        AssertArrayEquals(points, new int[] { 1, 3 });
        AssertFalse(graph.HasSidePath(0));
        it = graph.GetFiniteStrings(0, 1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        Term[] terms = graph.GetTerms("field", 0);
        AssertArrayEquals(terms, new Term[] { new Term("field", "fast") });
        AssertTrue(graph.HasSidePath(1));
        it = graph.GetFiniteStrings(1, 3);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "wi", "fi" }, new int[] { 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "wifi" }, new int[] { 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "wireless" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        AssertFalse(graph.HasSidePath(3));
        it = graph.GetFiniteStrings(3, -1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "network" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        terms = graph.GetTerms("field", 3);
        AssertArrayEquals(terms, new Term[] { new Term("field", "network") });
    }

    public virtual void TestStackedGraphWithGap()
    {
        TokenStream ts = new CannedTokenStream(Token("fast", 1, 1), Token("wi", 2, 1), Token("wifi", 0, 2), Token("wireless", 0, 2), Token("fi", 1, 1), Token("network", 1, 1));
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(ts);
        IEnumerator<TokenStream> it = graph.GetFiniteStrings();
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast", "wi", "fi", "network" }, new int[] { 1, 2, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast", "wifi", "network" }, new int[] { 1, 2, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast", "wireless", "network" }, new int[] { 1, 2, 1 });
        AssertFalse(it.MoveNext());
        int[] points = graph.ArticulationPoints();
        AssertArrayEquals(points, new int[] { 1, 3 });
        AssertFalse(graph.HasSidePath(0));
        it = graph.GetFiniteStrings(0, 1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        Term[] terms = graph.GetTerms("field", 0);
        AssertArrayEquals(terms, new Term[] { new Term("field", "fast") });
        AssertTrue(graph.HasSidePath(1));
        it = graph.GetFiniteStrings(1, 3);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "wi", "fi" }, new int[] { 2, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "wifi" }, new int[] { 2 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "wireless" }, new int[] { 2 });
        AssertFalse(it.MoveNext());
        AssertFalse(graph.HasSidePath(3));
        it = graph.GetFiniteStrings(3, -1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "network" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        terms = graph.GetTerms("field", 3);
        AssertArrayEquals(terms, new Term[] { new Term("field", "network") });
    }

    public virtual void TestStackedGraphWithRepeat()
    {
        TokenStream ts = new CannedTokenStream(Token("ny", 1, 4), Token("new", 0, 1), Token("new", 0, 3), Token("york", 1, 1), Token("city", 1, 2), Token("york", 1, 1), Token("is", 1, 1), Token("great", 1, 1));
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(ts);
        IEnumerator<TokenStream> it = graph.GetFiniteStrings();
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "ny", "is", "great" }, new int[] { 1, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "new", "york", "city", "is", "great" }, new int[] { 1, 1, 1, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "new", "york", "is", "great" }, new int[] { 1, 1, 1, 1 });
        AssertFalse(it.MoveNext());
        int[] points = graph.ArticulationPoints();
        AssertArrayEquals(points, new int[] { 4, 5 });
        AssertTrue(graph.HasSidePath(0));
        it = graph.GetFiniteStrings(0, 4);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "ny" }, new int[] { 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "new", "york", "city" }, new int[] { 1, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "new", "york" }, new int[] { 1, 1 });
        AssertFalse(it.MoveNext());
        AssertFalse(graph.HasSidePath(4));
        it = graph.GetFiniteStrings(4, 5);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "is" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        Term[] terms = graph.GetTerms("field", 4);
        AssertArrayEquals(terms, new Term[] { new Term("field", "is") });
        AssertFalse(graph.HasSidePath(5));
        it = graph.GetFiniteStrings(5, -1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "great" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        terms = graph.GetTerms("field", 5);
        AssertArrayEquals(terms, new Term[] { new Term("field", "great") });
    }

    public virtual void TestGraphWithRegularSynonym()
    {
        TokenStream ts = new CannedTokenStream(Token("fast", 1, 1), Token("speedy", 0, 1), Token("wi", 1, 1), Token("wifi", 0, 2), Token("fi", 1, 1), Token("network", 1, 1));
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(ts);
        IEnumerator<TokenStream> it = graph.GetFiniteStrings();
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast", "wi", "fi", "network" }, new int[] { 1, 1, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast", "wifi", "network" }, new int[] { 1, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "speedy", "wi", "fi", "network" }, new int[] { 1, 1, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "speedy", "wifi", "network" }, new int[] { 1, 1, 1 });
        AssertFalse(it.MoveNext());
        int[] points = graph.ArticulationPoints();
        AssertArrayEquals(points, new int[] { 1, 3 });
        AssertFalse(graph.HasSidePath(0));
        it = graph.GetFiniteStrings(0, 1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast" }, new int[] { 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "speedy" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        Term[] terms = graph.GetTerms("field", 0);
        AssertArrayEquals(terms, new Term[] { new Term("field", "fast"), new Term("field", "speedy") });
        AssertTrue(graph.HasSidePath(1));
        it = graph.GetFiniteStrings(1, 3);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "wi", "fi" }, new int[] { 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "wifi" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        AssertFalse(graph.HasSidePath(3));
        it = graph.GetFiniteStrings(3, -1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "network" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        terms = graph.GetTerms("field", 3);
        AssertArrayEquals(terms, new Term[] { new Term("field", "network") });
    }

    public virtual void TestMultiGraph()
    {
        TokenStream ts = new CannedTokenStream(Token("turbo", 1, 1), Token("fast", 0, 2), Token("charged", 1, 1), Token("wi", 1, 1), Token("wifi", 0, 2), Token("fi", 1, 1), Token("network", 1, 1));
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(ts);
        IEnumerator<TokenStream> it = graph.GetFiniteStrings();
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "turbo", "charged", "wi", "fi", "network" }, new int[] { 1, 1, 1, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "turbo", "charged", "wifi", "network" }, new int[] { 1, 1, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast", "wi", "fi", "network" }, new int[] { 1, 1, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast", "wifi", "network" }, new int[] { 1, 1, 1 });
        AssertFalse(it.MoveNext());
        int[] points = graph.ArticulationPoints();
        AssertArrayEquals(points, new int[] { 2, 4 });
        AssertTrue(graph.HasSidePath(0));
        it = graph.GetFiniteStrings(0, 2);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "turbo", "charged" }, new int[] { 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "fast" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        AssertTrue(graph.HasSidePath(2));
        it = graph.GetFiniteStrings(2, 4);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "wi", "fi" }, new int[] { 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "wifi" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        AssertFalse(graph.HasSidePath(4));
        it = graph.GetFiniteStrings(4, -1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "network" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        Term[] terms = graph.GetTerms("field", 4);
        AssertArrayEquals(terms, new Term[] { new Term("field", "network") });
    }

    public virtual void TestMultipleSidePaths()
    {
        // 0   1        2    3         4    5  6         7  8
        // the ny:4/new york wifi:5/wi fi:4 [] wifi:2/wi fi network
        TokenStream ts = new CannedTokenStream(Token("the", 1, 1), Token("ny", 1, 4), Token("new", 0, 1), Token("york", 1, 1), Token("wifi", 1, 5), Token("wi", 0, 1), Token("fi", 1, 4), Token("wifi", 2, 2), Token("wi", 0, 1), Token("fi", 1, 1), Token("network", 1, 1));
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(ts);
        IEnumerator<TokenStream> it = graph.GetFiniteStrings();
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "the", "ny", "wifi", "network" }, new int[] { 1, 1, 2, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "the", "ny", "wi", "fi", "network" }, new int[] { 1, 1, 2, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "the", "new", "york", "wifi", "network" }, new int[] { 1, 1, 1, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "the", "new", "york", "wi", "fi", "network" }, new int[] { 1, 1, 1, 1, 1, 1 });
        AssertFalse(it.MoveNext());
        int[] points = graph.ArticulationPoints();
        AssertArrayEquals(points, new int[] { 1, 7 });
        AssertFalse(graph.HasSidePath(0));
        it = graph.GetFiniteStrings(0, 1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "the" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        Term[] terms = graph.GetTerms("field", 0);
        AssertArrayEquals(terms, new Term[] { new Term("field", "the") });
        AssertTrue(graph.HasSidePath(1));
        it = graph.GetFiniteStrings(1, 7);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "ny", "wifi" }, new int[] { 1, 2 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "ny", "wi", "fi" }, new int[] { 1, 2, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "new", "york", "wifi" }, new int[] { 1, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "new", "york", "wi", "fi" }, new int[] { 1, 1, 1, 1 });
        AssertFalse(it.MoveNext());
        AssertFalse(graph.HasSidePath(7));
        it = graph.GetFiniteStrings(7, -1);
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "network" }, new int[] { 1 });
        AssertFalse(it.MoveNext());
        terms = graph.GetTerms("field", 7);
        AssertArrayEquals(terms, new Term[] { new Term("field", "network") });
    }

    public virtual void TestSidePathWithGap()
    {
        // 0    1               2  3  4             5
        // king alfred:3/alfred [] [] great/awesome ruled
        CannedTokenStream cts = new CannedTokenStream(Token("king", 1, 1), Token("alfred", 1, 4), Token("alfred", 0, 1), Token("great", 3, 1), Token("awesome", 0, 1), Token("ruled", 1, 1));
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(cts);
        IEnumerator<TokenStream> it = graph.GetFiniteStrings();
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "king", "alfred", "ruled" }, new int[] { 1, 1, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "king", "alfred", "great", "ruled" }, new int[] { 1, 1, 3, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "king", "alfred", "awesome", "ruled" }, new int[] { 1, 1, 3, 1 });
        AssertFalse(it.MoveNext());
    }

    public virtual void TestMultipleSidePathsWithGaps()
    {
        // king alfred:4/alfred [] [] saxons:3 [] wessex ruled
        CannedTokenStream cts = new CannedTokenStream(Token("king", 1, 1), Token("alfred", 1, 4), Token("alfred", 0, 1), Token("saxons", 3, 3), Token("wessex", 2, 1), Token("ruled", 1, 1));
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(cts);
        IEnumerator<TokenStream> it = graph.GetFiniteStrings();
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "king", "alfred", "wessex", "ruled" }, new int[] { 1, 1, 2, 1 });
        AssertTrue(it.MoveNext());
        AssertTokenStream(it.Current, new string[] { "king", "alfred", "saxons", "ruled" }, new int[] { 1, 1, 3, 1 });
        AssertFalse(it.MoveNext());
    }

    public virtual void TestLongTokenStreamStackOverflowError()
    {
        List<Token> tokens = new AnonymousList();
        // Add in too many tokens to get a high depth graph
        for (int i = 0; i < 1024 + 1; i++)
        {
            tokens.Add(Token("network", 1, 1));
        }

        TokenStream ts = new CannedTokenStream(tokens.ToArray());
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(ts);
        AssertThrows(typeof(ArgumentException), () => graph.ArticulationPoints());
    }

    private sealed class AnonymousList : List<Token>
    {
        public AnonymousList()
        {
            Add(Token("fast", 1, 1));
            Add(Token("wi", 1, 1));
            Add(Token("wifi", 0, 2));
            Add(Token("fi", 1, 1));
        }
    }
}