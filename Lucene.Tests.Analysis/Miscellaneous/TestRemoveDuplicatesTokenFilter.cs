using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Synonym;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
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
public class TestRemoveDuplicatesTokenFilter : BaseTokenStreamTestCase
{
    public static Token Tok(int pos, string t, int start, int end)
    {
        Token tok = new Token(t, start, end);
        tok.SetPositionIncrement(pos);
        return tok;
    }

    public static Token Tok(int pos, string t)
    {
        return Tok(pos, t, 0, 0);
    }

    public virtual void TestDups(string expected, params Token[] tokens)
    {
        IEnumerator<Token> toks = DummyArrays.AsList(tokens).GetEnumerator();
        TokenStream ts = new RemoveDuplicatesTokenFilter((new AnonymousTokenStream(toks)));
        AssertTokenStreamContents(ts, expected.SplitRegex("\\s"));
    }

    private sealed class AnonymousTokenStream : TokenStream
    {
        internal CharTermAttribute termAtt;
        internal OffsetAttribute offsetAtt;
        internal PositionIncrementAttribute posIncAtt;
        public override bool IncrementToken()
        {
            if (toks.MoveNext())
            {
                ClearAttributes();
                Token tok = toks.Current;
                termAtt.SetEmpty().Append(tok);
                offsetAtt.SetOffset(tok.StartOffset(), tok.EndOffset());
                posIncAtt.SetPositionIncrement(tok.GetPositionIncrement());
                return true;
            }
            else
            {
                return false;
            }
        }

        private readonly IEnumerator<Token> toks;
        public AnonymousTokenStream(IEnumerator<Token> toks)
        {
            this.toks = toks;
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
            posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        }
    }

    public virtual void TestNoDups()
    {
        TestDups("A B B C D E", Tok(1, "A", 0, 4), Tok(1, "B", 5, 10), Tok(1, "B", 11, 15), Tok(1, "C", 16, 20), Tok(0, "D", 16, 20), Tok(1, "E", 21, 25));
    }

    public virtual void TestSimpleDups()
    {
        TestDups("A B C D E", Tok(1, "A", 0, 4), Tok(1, "B", 5, 10), Tok(0, "B", 11, 15), Tok(1, "C", 16, 20), Tok(0, "D", 16, 20), Tok(1, "E", 21, 25));
    }

    public virtual void TestComplexDups()
    {
        TestDups("A B C D E F G H I J K", Tok(1, "A"), Tok(1, "B"), Tok(0, "B"), Tok(1, "C"), Tok(1, "D"), Tok(0, "D"), Tok(0, "D"), Tok(1, "E"), Tok(1, "F"), Tok(0, "F"), Tok(1, "G"), Tok(0, "H"), Tok(0, "H"), Tok(1, "I"), Tok(1, "J"), Tok(0, "K"), Tok(0, "J"));
    }

    // some helper methods for the below test with synonyms
    private string RandomNonEmptyString()
    {
        while (true)
        {
            string s = TestUtil.RandomUnicodeString(Random()).Trim();
            if (s.Length != 0 && s.IndexOf('\0') == -1)
            {
                return s;
            }
        }
    }

    private void Add(SynonymMap.Builder b, string input, string output, bool keepOrig)
    {
        b.Add(new CharsRef(input.ReplaceAll(" +", "\0")), new CharsRef(output.ReplaceAll(" +", "\0")), keepOrig);
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        int numIters = AtLeast(3);
        for (int i = 0; i < numIters; i++)
        {
            SynonymMap.Builder b = new SynonymMap.Builder(Random().NextBoolean());
            int numEntries = AtLeast(10);
            for (int j = 0; j < numEntries; j++)
            {
                Add(b, RandomNonEmptyString(), RandomNonEmptyString(), Random().NextBoolean());
            }

            SynonymMap map = b.Build();
            bool ignoreCase = Random().NextBoolean();
            Analyzer analyzer = new AnonymousAnalyzer(map, ignoreCase);
            CheckRandomData(Random(), analyzer, 200);
            analyzer.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.SIMPLE, true);
            TokenStream stream = new SynonymGraphFilter(tokenizer, map, ignoreCase);
            return new TokenStreamComponents(tokenizer, new RemoveDuplicatesTokenFilter(stream));
        }

        private readonly SynonymMap map;
        private readonly bool ignoreCase;
        public AnonymousAnalyzer(SynonymMap map, bool ignoreCase)
        {
            this.map = map;
            this.ignoreCase = ignoreCase;
        }
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer1();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new RemoveDuplicatesTokenFilter(tokenizer));
        }
    }
}