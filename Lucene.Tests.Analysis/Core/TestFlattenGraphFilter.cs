using Lucene.Analysis;
using Lucene.Analysis.Synonym;
using Lucene.Tests.Analysis;
using Lucene.Util;
using Lucene.Util.Automaton;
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

namespace Lucene.Analysis.Core;
public class TestFlattenGraphFilter : BaseTokenStreamTestCase
{
    private static Token Token(string term, int posInc, int posLength, int startOffset, int endOffset)
    {
        Token t = new Token(term, startOffset, endOffset);
        t.SetPositionIncrement(posInc);
        t.SetPositionLength(posLength);
        return t;
    }

    public virtual void TestSimpleMock()
    {
        Analyzer a = new AnonymousAnalyzer();
        AssertAnalyzesTo(a, "wtf happened", new string[] { "wtf", "happened" }, new int[] { 0, 4 }, new int[] { 3, 12 }, null, new int[] { 1, 1 }, new int[] { 1, 1 }, true);
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.SIMPLE, true);
            TokenStream ts = new FlattenGraphFilter(tokenizer);
            return new TokenStreamComponents(tokenizer, ts);
        }
    }

    // Make sure graph is unchanged if it's already flat
    public virtual void TestAlreadyFlatten()
    {
        TokenStream @in = new CannedTokenStream(0, 12, Token("wtf", 1, 1, 0, 3), Token("what", 0, 1, 0, 3), Token("wow", 0, 1, 0, 3), Token("the", 1, 1, 0, 3), Token("that's", 0, 1, 0, 3), Token("fudge", 1, 1, 0, 3), Token("funny", 0, 1, 0, 3), Token("happened", 1, 1, 4, 12));
        TokenStream @out = new FlattenGraphFilter(@in);
        // ... but on output, it's flattened to wtf/what/wow that's/the fudge/funny happened:
        AssertTokenStreamContents(@out, new string[] { "wtf", "what", "wow", "the", "that's", "fudge", "funny", "happened" }, new int[] { 0, 0, 0, 0, 0, 0, 0, 4 }, new int[] { 3, 3, 3, 3, 3, 3, 3, 12 }, new int[] { 1, 0, 0, 1, 0, 1, 0, 1 }, new int[] { 1, 1, 1, 1, 1, 1, 1, 1 }, 12);
    }

    public virtual void TestWTF1()
    {
        // "wow that's funny" and "what the fudge" are separate side paths, in parallel with "wtf", on
        // input:
        TokenStream @in = new CannedTokenStream(0, 12, Token("wtf", 1, 5, 0, 3), Token("what", 0, 1, 0, 3), Token("wow", 0, 3, 0, 3), Token("the", 1, 1, 0, 3), Token("fudge", 1, 3, 0, 3), Token("that's", 1, 1, 0, 3), Token("funny", 1, 1, 0, 3), Token("happened", 1, 1, 4, 12));
        TokenStream @out = new FlattenGraphFilter(@in);
        // ... but on output, it's flattened to wtf/what/wow that's/the fudge/funny happened:
        AssertTokenStreamContents(@out, new string[] { "wtf", "what", "wow", "the", "that's", "fudge", "funny", "happened" }, new int[] { 0, 0, 0, 0, 0, 0, 0, 4 }, new int[] { 3, 3, 3, 3, 3, 3, 3, 12 }, new int[] { 1, 0, 0, 1, 0, 1, 0, 1 }, new int[] { 3, 1, 1, 1, 1, 1, 1, 1 }, 12);
    }

    /// <summary>
    /// Same as testWTF1 except the "wtf" token comes out later
    /// </summary>
    public virtual void TestWTF2()
    {
        // "wow that's funny" and "what the fudge" are separate side paths, in parallel with "wtf", on
        // input:
        TokenStream @in = new CannedTokenStream(0, 12, Token("what", 1, 1, 0, 3), Token("wow", 0, 3, 0, 3), Token("wtf", 0, 5, 0, 3), Token("the", 1, 1, 0, 3), Token("fudge", 1, 3, 0, 3), Token("that's", 1, 1, 0, 3), Token("funny", 1, 1, 0, 3), Token("happened", 1, 1, 4, 12));
        TokenStream @out = new FlattenGraphFilter(@in);
        // ... but on output, it's flattened to wtf/what/wow that's/the fudge/funny happened:
        AssertTokenStreamContents(@out, new string[] { "what", "wow", "wtf", "the", "that's", "fudge", "funny", "happened" }, new int[] { 0, 0, 0, 0, 0, 0, 0, 4 }, new int[] { 3, 3, 3, 3, 3, 3, 3, 12 }, new int[] { 1, 0, 0, 1, 0, 1, 0, 1 }, new int[] { 1, 1, 3, 1, 1, 1, 1, 1 }, 12);
    }

    public virtual void TestNonGreedySynonyms()
    {
        TokenStream @in = new CannedTokenStream(0, 20, Token("wizard", 1, 1, 0, 6), Token("wizard_of_oz", 0, 3, 0, 12), Token("of", 1, 1, 7, 9), Token("oz", 1, 1, 10, 12), Token("oz_screams", 0, 2, 10, 20), Token("screams", 1, 1, 13, 20));
        TokenStream @out = new FlattenGraphFilter(@in);
        // ... but on output, it's flattened to wtf/what/wow that's/the fudge/funny happened:
        AssertTokenStreamContents(@out, new string[] { "wizard", "wizard_of_oz", "of", "oz", "oz_screams", "screams" }, new int[] { 0, 0, 7, 10, 10, 13 }, new int[] { 6, 12, 9, 12, 20, 20 }, new int[] { 1, 0, 1, 1, 0, 1 }, new int[] { 1, 3, 1, 1, 2, 1 }, 20);
    }

    public virtual void TestNonGraph()
    {
        TokenStream @in = new CannedTokenStream(0, 22, Token("hello", 1, 1, 0, 5), Token("pseudo", 1, 1, 6, 12), Token("world", 1, 1, 13, 18), Token("fun", 1, 1, 19, 22));
        TokenStream @out = new FlattenGraphFilter(@in);
        // ... but on output, it's flattened to wtf/what/wow that's/the fudge/funny happened:
        AssertTokenStreamContents(@out, new string[] { "hello", "pseudo", "world", "fun" }, new int[] { 0, 6, 13, 19 }, new int[] { 5, 12, 18, 22 }, new int[] { 1, 1, 1, 1 }, new int[] { 1, 1, 1, 1 }, 22);
    }

    public virtual void TestSimpleHole()
    {
        TokenStream @in = new CannedTokenStream(0, 13, Token("hello", 1, 1, 0, 5), Token("hole", 2, 1, 6, 10), Token("fun", 1, 1, 11, 13));
        TokenStream @out = new FlattenGraphFilter(@in);
        AssertTokenStreamContents(@out, new string[] { "hello", "hole", "fun" }, new int[] { 0, 6, 11 }, new int[] { 5, 10, 13 }, new int[] { 1, 2, 1 }, new int[] { 1, 1, 1 }, 13);
    }

    public virtual void TestHoleUnderSyn()
    {
        TokenStream @in = new CannedTokenStream(0, 12, Token("wizard", 1, 1, 0, 6), Token("woz", 0, 3, 0, 12), Token("oz", 2, 1, 10, 12));
        TokenStream @out = new FlattenGraphFilter(@in);
        AssertTokenStreamContents(@out, new string[] { "wizard", "woz", "oz" }, new int[] { 0, 0, 10 }, new int[] { 6, 12, 12 }, new int[] { 1, 0, 2 }, new int[] { 1, 3, 1 }, 12);
    }

    public virtual void TestStrangelyNumberedNodes()
    {
        // Uses only nodes 0, 2, 3, i.e. 1 is just never used (it is not a hole!!)
        TokenStream @in = new CannedTokenStream(0, 27, Token("dog", 1, 3, 0, 5), Token("puppy", 0, 3, 0, 5), Token("flies", 3, 1, 6, 11));
        TokenStream @out = new FlattenGraphFilter(@in);
        AssertTokenStreamContents(@out, new string[] { "dog", "puppy", "flies" }, new int[] { 0, 0, 6 }, new int[] { 5, 5, 11 }, new int[] { 1, 0, 1 }, new int[] { 1, 1, 1 }, 27);
    }

    public virtual void TestTwoLongParallelPaths()
    {
        // "a a a a a a" in parallel with "b b b b b b"
        TokenStream @in = new CannedTokenStream(0, 11, Token("a", 1, 1, 0, 1), Token("b", 0, 2, 0, 1), Token("a", 1, 2, 2, 3), Token("b", 1, 2, 2, 3), Token("a", 1, 2, 4, 5), Token("b", 1, 2, 4, 5), Token("a", 1, 2, 6, 7), Token("b", 1, 2, 6, 7), Token("a", 1, 2, 8, 9), Token("b", 1, 2, 8, 9), Token("a", 1, 2, 10, 11), Token("b", 1, 2, 10, 11));
        TokenStream @out = new FlattenGraphFilter(@in);
        // ... becomes flattened to a single path with overlapping a/b token between each node:
        AssertTokenStreamContents(@out, new string[] { "a", "b", "a", "b", "a", "b", "a", "b", "a", "b", "a", "b" }, new int[] { 0, 0, 2, 2, 4, 4, 6, 6, 8, 8, 10, 10 }, new int[] { 1, 1, 3, 3, 5, 5, 7, 7, 9, 9, 11, 11 }, new int[] { 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0 }, new int[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 }, 11);
    }

    // b has a posInc of 1, which is correct, but no edge ever visited that node.
    // After hole recovery 'b' and 'c' should still be under 'abc'
    // assert disabled = pos length of abc = 4
    // assert enabled = AssertionError: outputEndNode=3 vs inputTo=2
    public virtual void TestAltPathFirstStepHole()
    {
        TokenStream @in = new CannedTokenStream(0, 3, Token("abc", 1, 3, 0, 3), Token("b", 1, 1, 1, 2), Token("c", 1, 1, 2, 3));
        TokenStream @out = new FlattenGraphFilter(@in);
        AssertTokenStreamContents(@out, new string[] { "abc", "b", "c" }, new int[] { 0, 1, 2 }, new int[] { 3, 2, 3 }, new int[] { 1, 1, 1 }, new int[] { 3, 1, 1 }, 3);
    }

    // Last node in an alt path fixes output node of long path. In this graph the follow-up node fixes
    // that.
    // incorrect pos length of abc = 1
    public virtual void TestAltPathLastStepHole()
    {
        TokenStream @in = new CannedTokenStream(0, 4, Token("abc", 1, 3, 0, 3), Token("a", 0, 1, 0, 1), Token("b", 1, 1, 1, 2), Token("d", 2, 1, 3, 4));
        TokenStream @out = new FlattenGraphFilter(@in);
        AssertTokenStreamContents(@out, new string[] { "abc", "a", "b", "d" }, new int[] { 0, 0, 1, 3 }, new int[] { 1, 1, 2, 4 }, new int[] { 1, 0, 1, 2 }, new int[] { 3, 1, 1, 1 }, 4);
    }

    // Check to see how multiple holes in a row are preserved.
    public virtual void TestLongHole()
    {
        TokenStream @in = new CannedTokenStream(0, 28, Token("hello", 1, 1, 0, 5), Token("hole", 5, 1, 20, 24), Token("fun", 1, 1, 25, 28));
        TokenStream @out = new FlattenGraphFilter(@in);
        AssertTokenStreamContents(@out, new string[] { "hello", "hole", "fun" }, new int[] { 0, 20, 25 }, new int[] { 5, 24, 28 }, new int[] { 1, 2, 1 }, new int[] { 1, 1, 1 }, 28);
    }

    // multiple nodes missing in the alt path.
    // assert disabled = nothing
    // assert enabled = AssertionError
    public virtual void TestAltPathLastStepLongHole()
    {
        TokenStream @in = new CannedTokenStream(0, 4, Token("abc", 1, 3, 0, 3), Token("a", 0, 1, 0, 1), Token("d", 3, 1, 3, 4));
        TokenStream @out = new FlattenGraphFilter(@in);
        AssertTokenStreamContents(@out, new string[] { "abc", "a", "d" }, new int[] { 0, 0, 3 }, new int[] { 1, 1, 4 }, new int[] { 1, 0, 2 }, new int[] { 2, 1, 1 }, 4);
    }

    // LUCENE-8723
    // Token stream ends without any edge to fix the long edge's output node
    // assert disabled = dropped token
    // assert enabled = AssertionError: 2
    public virtual void TestAltPathLastStepHoleWithoutEndToken()
    {
        TokenStream @in = new CannedTokenStream(0, 2, Token("abc", 1, 3, 0, 3), Token("a", 0, 1, 0, 1), Token("b", 1, 1, 1, 2));
        TokenStream @out = new FlattenGraphFilter(@in);
        AssertTokenStreamContents(@out, new string[] { "abc", "a", "b" }, new int[] { 0, 0, 1 }, new int[] { 1, 1, 2 }, new int[] { 1, 0, 1 }, new int[] { 1, 1, 1 }, 2);
    }

    // similar to AltPathLastStepHoleWithoutEndToken, but instead of no token to trigger long path
    // resolution,
    // the next token has no way to reference to the long path so we have to resolve as if that last
    // token wasn't present.
    public virtual void TestAltPathLastStepHoleFollowedByHole()
    {
        TokenStream @in = new CannedTokenStream(0, 5, Token("abc", 1, 3, 0, 3), Token("b", 1, 1, 1, 2), Token("e", 3, 1, 4, 5));
        TokenStream @out = new FlattenGraphFilter(@in);
        AssertTokenStreamContents(@out, new string[] { "abc", "b", "e" }, new int[] { 0, 1, 4 }, new int[] { 3, 2, 5 }, new int[] { 1, 1, 2 }, new int[] { 1, 1, 1 }, 5);
    }

    // Two Shingled long paths pass each other which gives a flattened graph with tokens backing up a
    // lot.
    public virtual void TestShingledGap()
    {
        TokenStream @in = new CannedTokenStream(0, 5, Token("abc", 1, 3, 0, 3), Token("a", 0, 1, 0, 1), Token("b", 1, 1, 1, 2), Token("cde", 1, 3, 2, 5), Token("d", 1, 1, 3, 4), Token("e", 1, 1, 4, 5));
        TokenStream @out = new FlattenGraphFilter(@in);
        AssertTokenStreamContents(@out, new string[] { "abc", "a", "d", "b", "cde", "e" }, new int[] { 0, 0, 3, 3, 4, 4 }, new int[] { 1, 1, 3, 3, 5, 5 }, new int[] { 1, 0, 1, 0, 1, 0 }, new int[] { 1, 1, 1, 1, 1, 1 }, 5);
    }

    // With shingles, token order may change during flattening.
    // We need to be careful not to free input nodes if they still have unreleased edges.
    // with/without exceptions ArrayIndexOutOfBoundsException
    public virtual void TestShingledGapWithHoles()
    {
        TokenStream @in = new CannedTokenStream(0, 5, Token("abc", 1, 3, 0, 3), Token("b", 1, 1, 1, 2), Token("cde", 1, 3, 2, 5), Token("d", 1, 1, 3, 4), Token("e", 1, 1, 4, 5));
        TokenStream @out = new FlattenGraphFilter(@in);
        AssertTokenStreamContents(@out, new string[] { "abc", "d", "b", "cde", "e" }, new int[] { 0, 3, 3, 4, 4 }, new int[] { 3, 3, 3, 5, 5 }, new int[] { 1, 1, 0, 1, 0 }, new int[] { 1, 1, 1, 1, 1 }, 5);
    }

    // When the first token is a hole there is no original token to offset from.
    public virtual void TestFirstTokenHole()
    {
        TokenStream @in = new CannedTokenStream(0, 9, Token("start", 2, 1, 0, 5));
        TokenStream @out = new FlattenGraphFilter(@in);
        AssertTokenStreamContents(@out, new string[] { "start" }, new int[] { 0 }, new int[] { 5 }, new int[] { 2 }, new int[] { 1 }, 9);
    }

    // The singled token starts from a hole.
    // Hole recovery will cause the shingled token to start later in the output than its alternate
    // paths.
    // This will result in it being released too early.
    public virtual void TestShingleFromGap()
    {
        TokenStream @in = new CannedTokenStream(0, 9, Token("a", 1, 1, 4, 8), Token("abc", 0, 3, 4, 7), Token("cd", 2, 2, 6, 8), Token("d", 1, 1, 7, 8), Token("e", 1, 1, 8, 9));
        TokenStream @out = new FlattenGraphFilter(@in);
        AssertTokenStreamContents(@out, new string[] { "a", "abc", "d", "cd", "e" }, new int[] { 4, 4, 7, 7, 8 }, new int[] { 7, 7, 8, 8, 9 }, new int[] { 1, 0, 1, 1, 1 }, new int[] { 1, 1, 2, 1, 1 }, 9);
    }

    public virtual void TestShingledGapAltPath()
    {
        TokenStream @in = new CannedTokenStream(0, 4, Token("abc", 1, 3, 0, 3), Token("abcd", 0, 4, 0, 4), Token("cd", 2, 2, 2, 4));
        TokenStream @out = new FlattenGraphFilter(@in);
        AssertTokenStreamContents(@out, new string[] { "abc", "abcd", "cd" }, new int[] { 0, 0, 2 }, new int[] { 3, 4, 4 }, new int[] { 1, 0, 1 }, new int[] { 1, 2, 1 }, 4);
    }

    // Lots of shingles and alternate paths connecting to each other. One edge 'c' missing between
    // 'ab' and 'def'
    public virtual void TestHeavilyConnectedGraphWithGap()
    {
        TokenStream @in = new CannedTokenStream(0, 7, Token("a", 1, 1, 0, 1), Token("ab", 0, 2, 0, 2), Token("abcdef", 0, 6, 0, 6), Token("abcd", 0, 4, 0, 4), Token("bcdef", 1, 5, 1, 7), Token("def", 2, 3, 4, 7), Token("e", 1, 1, 5, 6), Token("f", 1, 1, 6, 7));
        TokenStream @out = new FlattenGraphFilter(@in);
        AssertTokenStreamContents(@out, new string[] { "a", "ab", "abcdef", "abcd", "bcdef", "e", "def", "f" }, new int[] { 0, 0, 0, 0, 5, 5, 6, 6 }, new int[] { 1, 1, 7, 1, 7, 6, 7, 7 }, new int[] { 1, 0, 0, 0, 1, 0, 1, 0 }, new int[] { 1, 1, 3, 1, 2, 1, 1, 1 }, 7);
    }

    // This graph can create a disconnected input node that is farther ahead in the output than its
    // subsequent input node.
    // Exceptions: Free too early or dropped tokens.
    public virtual void TestShingleWithLargeLeadingGap()
    {
        TokenStream @in = new CannedTokenStream(0, 6, Token("abcde", 1, 5, 0, 5), Token("ef", 4, 2, 4, 6), Token("f", 1, 1, 5, 6));
        TokenStream @out = new FlattenGraphFilter(@in);
        AssertTokenStreamContents(@out, new string[] { "abcde", "f", "ef" }, new int[] { 0, 5, 5 }, new int[] { 5, 6, 6 }, new int[] { 1, 1, 0 }, new int[] { 1, 1, 1 }, 6);
    }

    /// <summary>
    /// build CharsRef containing 2-4 tokens
    /// </summary>
    /// <param name = "tokens">vocabulary of tokens</param>
    /// <param name = "charsRefBuilder">CharsRefBuilder</param>
    /// <param name = "random">Random for selecting tokens</param>
    /// <returns>Charsref containing 2-4 tokens.</returns>
    private CharsRef BuildMultiTokenCharsRef(string[] tokens, CharsRefBuilder charsRefBuilder, Random random)
    {
        int srcLen = random.NextInt(2) + 2;
        string[] srcTokens = new string[srcLen];
        for (int pos = 0; pos < srcLen; pos++)
        {
            srcTokens[pos] = tokens[Random().NextInt(tokens.Length)];
        }

        SynonymMap.Builder.Join(srcTokens, charsRefBuilder);
        return charsRefBuilder.ToCharsRef();
    }

    // Create a random graph then delete some edges to see if we can trip up FlattenGraphFilter
    public virtual void TestRandomGraphs()
    {
        string[] baseTokens = new string[]
        {
            "t1",
            "t2",
            "t3",
            "t4"
        };
        string[] synTokens = new string[]
        {
            "s1",
            "s2",
            "s3",
            "s4"
        };
        SynonymMap.Builder mapBuilder = new SynonymMap.Builder();
        CharsRefBuilder charRefBuilder = new CharsRefBuilder();
        Random random = Random();
        // between 10 and 20 synonym entries
        int synCount = random.NextInt(10) + 10;
        for (int i = 0; i < synCount; i++)
        {
            int type = random.NextInt(4);
            CharsRef src;
            CharsRef dest;
            switch (type)
            {
                case 0:
                    // 1:1
                    src = charRefBuilder.Append(baseTokens[random.NextInt(baseTokens.Length)]).ToCharsRef();
                    charRefBuilder.Clear();
                    dest = charRefBuilder.Append(synTokens[random.NextInt(synTokens.Length)]).ToCharsRef();
                    charRefBuilder.Clear();
                    break;
                case 1:
                    // many:1
                    src = BuildMultiTokenCharsRef(baseTokens, charRefBuilder, random);
                    charRefBuilder.Clear();
                    dest = charRefBuilder.Append(synTokens[random.NextInt(synTokens.Length)]).ToCharsRef();
                    charRefBuilder.Clear();
                    break;
                case 2:
                    // 1:many
                    src = charRefBuilder.Append(baseTokens[random.NextInt(baseTokens.Length)]).ToCharsRef();
                    charRefBuilder.Clear();
                    dest = BuildMultiTokenCharsRef(synTokens, charRefBuilder, random);
                    charRefBuilder.Clear();
                    break;
                default:
                    // many:many
                    src = BuildMultiTokenCharsRef(baseTokens, charRefBuilder, random);
                    charRefBuilder.Clear();
                    dest = BuildMultiTokenCharsRef(synTokens, charRefBuilder, random);
                    charRefBuilder.Clear();
                    break;
            }

            mapBuilder.Add(src, dest, true);
        }

        SynonymMap synMap = mapBuilder.Build();
        int stopWordCount = random.NextInt(4) + 1;
        CharArraySet stopWords = new CharArraySet(stopWordCount, true);
        while (stopWords.Count() < stopWordCount)
        {
            int index = random.NextInt(baseTokens.Length + synTokens.Length);
            string[] tokenArray = baseTokens;
            if (index >= baseTokens.Length)
            {
                index -= baseTokens.Length;
                tokenArray = synTokens;
            }

            stopWords.Add(tokenArray[index]);
        }

        Analyzer withFlattenGraph = new AnonymousAnalyzer1(synMap, stopWords);
        int tokenCount = random.NextInt(20) + 20;
        IList<string> stringTokens = new List();
        while (stringTokens.Count < tokenCount)
        {
            stringTokens.Add(baseTokens[random.NextInt(baseTokens.Length)]);
        }

        string text = String.Join(" ", stringTokens);
        // FlattenGraphFilter can create inconsistent offsets.
        // If that is resolved we can check offsets
        // Until then converting to automaton will pull text through and check if we hit asserts.
        // checkAnalysisConsistency(random, withFlattenGraph, false, text);
        TokenStreamToAutomaton tsta = new TokenStreamToAutomaton();
        TokenStream flattenedTokenStream = withFlattenGraph.TokenStream("field", text);
        AssertFalse(Operations.HasDeadStates(tsta.ToAutomaton(flattenedTokenStream)));
        flattenedTokenStream.Dispose(); /*
       CheckGeneralization can get VERY slow as matching holes to tokens or other holes generates a lot of potentially valid paths.
       Analyzer withoutFlattenGraph =
           new Analyzer() {
             @Override
             protected TokenStreamComponents createComponents(String fieldName) {
               Tokenizer in = new WhitespaceTokenizer();
               TokenStream result = new SynonymGraphFilter(in, synMap, true);
               result = new StopFilter(result, stopWords);
               return new TokenStreamComponents(in, result);
             }
           };
       checkGeneralization(
           withFlattenGraph.tokenStream("field", text),
           withoutFlattenGraph.tokenStream("field", text));

    */
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer @in = new WhitespaceTokenizer();
            TokenStream result = new SynonymGraphFilter(@in, synMap, true);
            result = new StopFilter(result, stopWords);
            result = new FlattenGraphFilter(result);
            return new TokenStreamComponents(@in, result);
        }

        private readonly SynonymMap synMap;
        private readonly CharArraySet stopWords;
        public AnonymousAnalyzer1(SynonymMap synMap, CharArraySet stopWords)
        {
            this.synMap = synMap;
            this.stopWords = stopWords;
        }
    }

    /*
     * Make some strings, make an automaton that accepts those strings, convert that automaton into a TokenStream,
     * flatten it, back to an automaton, and see if the original strings are still accepted.
     */
    public virtual void TestPathsNotLost()
    {
        int wordCount = Random().NextInt(5) + 5;
        IList<BytesRef> acceptStrings = new LinkedList();
        for (int i = 0; i < wordCount; i++)
        {
            int wordLen = Random().NextInt(5) + 5;
            BytesRef @ref = new BytesRef(wordLen);
            @ref.length = wordLen;
            @ref.offset = 0;
            for (int j = 0; j < wordLen; j++)
            {
                @ref.bytes[j] = (byte)((Random().NextInt(5) + 65));
            }

            acceptStrings.Add(@ref);
        }

        acceptStrings.Sort(Comparator.NaturalOrder());
        acceptStrings = acceptStrings.Stream().Limit(wordCount).ToList();
        Lucene.Util.Automaton.Automaton nonFlattenedAutomaton = Automata.MakeStringUnion(acceptStrings);
        TokenStream ts = AutomatonToTokenStream.ToTokenStream(nonFlattenedAutomaton);
        TokenStream flattenedTokenStream = new FlattenGraphFilter(ts);
        TokenStreamToAutomaton tsta = new TokenStreamToAutomaton();
        Lucene.Util.Automaton.Automaton flattenedAutomaton = tsta.ToAutomaton(flattenedTokenStream);
        // TokenStreamToAutomaton adds position increment transitions into the automaton.
        IList<BytesRef> acceptStringsWithPosSep = CreateAcceptStringsWithPosSep(acceptStrings);
        foreach (BytesRef acceptString in acceptStringsWithPosSep)
        {
            AssertTrue("string not accepted " + acceptString.Utf8ToString(), RecursivelyValidate(acceptString, 0, 0, flattenedAutomaton));
        }
    }

    /// <summary>
    /// adds POS_SEP bytes between bytes to match TokenStreamToAutomaton format.
    /// </summary>
    /// <param name = "acceptStrings">Byte refs of accepted strings. Each byte is a transition</param>
    /// <returns>List of ByteRefs where each byte is separated by a POS_SEP byte.</returns>
    private IList<BytesRef> CreateAcceptStringsWithPosSep(IList<BytesRef> acceptStrings)
    {
        IList<BytesRef> acceptStringsWithPosSep = new List();
        foreach (BytesRef acceptString in acceptStrings)
        {
            BytesRef withPosSep = new BytesRef(acceptString.length * 2 - 1);
            withPosSep.length = acceptString.length * 2 - 1;
            withPosSep.offset = 0;
            for (int i = 0; i < acceptString.length; i++)
            {
                withPosSep.bytes[i * 2] = acceptString.bytes[i];
                if (i * 2 + 1 < withPosSep.length)
                {
                    withPosSep.bytes[i * 2 + 1] = TokenStreamToAutomaton.POS_SEP;
                }
            }

            acceptStringsWithPosSep.Add(withPosSep);
        }

        return acceptStringsWithPosSep;
    }

    /// <summary>
    /// Checks if acceptString is accepted by the automaton. Automaton may be an NFA.
    /// </summary>
    /// <param name = "acceptString">String to test</param>
    /// <param name = "acceptStringIndex">current index into acceptString, initial value should be 0</param>
    /// <param name = "state">state to transition from. initial value should be 0</param>
    /// <param name = "automaton">Automaton to test</param>
    /// <returns>true if acceptString is accepted by the automaton. otherwise false.</returns>
    /// <summary>
    /// This method checks if strings that lead to the accept state of the not flattened TokenStream
    /// also lead to the accept state in the flattened TokenStream. This gets complicated when you
    /// factor in holes. The FlattenGraphFilter will remove alternate paths that are made entirely of
    /// holes. An alternate path of Holes is indistinguishable from a path that just has long
    /// lengths(ex: testStrangelyNumberedNodes). Also alternate paths that end in multiple holes could
    /// be interpreted as sequential holes after the branching has converged during flattening. This
    /// leads to a lot of weird logic about navigating around holes that may compromise the accuracy of
    /// this test.
    /// </summary>
    /// <param name = "flattened">flattened TokenStream</param>
    /// <param name = "notFlattened">not flattened TokenStream</param>
    /// <exception cref = "IOException">on error creating Automata</exception>
    /// <summary>
    /// gets up to 10000 strings that lead to accept state in the given automaton.
    /// </summary>
    /// <param name = "automaton">automaton</param>
    /// <returns>list of accept sequences</returns>
    /// <summary>
    /// </summary>
    /// <param name = "automaton">automaton to generate strings from</param>
    /// <param name = "state">state to start at</param>
    /// <param name = "prefix">string prefix</param>
    /// <param name = "acceptedSequences">List of strings build so far.</param>
    /// <param name = "limit">maximum number of acceptedSequences.</param>
    public virtual bool RecursivelyValidate(BytesRef acceptString, int acceptStringIndex, int state, Lucene.Util.Automaton.Automaton automaton)
    {
        if (acceptStringIndex == acceptString.length)
        {
            return automaton.IsAccept(state);
        }

        Transition transition = new Transition();
        automaton.InitTransition(state, transition);
        int numTransitions = automaton.GetNumTransitions(state);
        bool accept = false;
        // Automaton can be NFA, so we need to check all matching transitions
        for (int i = 0; i < numTransitions; i++)
        {
            automaton.GetTransition(state, i, transition);
            if (transition.min <= acceptString.bytes[acceptStringIndex] && transition.max >= acceptString.bytes[acceptStringIndex])
            {
                accept = RecursivelyValidate(acceptString, acceptStringIndex + 1, transition.dest, automaton);
            }

            if (accept == true)
            {
                break;
            }
        }

        return accept;
    } /* private void checkGeneralization(TokenStream flattened, TokenStream notFlattened)
      throws IOException {
    TokenStreamToAutomaton tsta = new TokenStreamToAutomaton();

    List<LinkedList<Integer>> acceptStrings = getAcceptStrings(tsta.toAutomaton(notFlattened));
    checkAcceptStrings(acceptStrings, tsta.toAutomaton(flattened));
    flattened.close();
    notFlattened.close();
  }*/ /* private List<LinkedList<Integer>> getAcceptStrings(Automaton automaton) {
    List<LinkedList<Integer>> acceptedSequences = new LinkedList<>();
    LinkedList<Integer> prefix = new LinkedList<>();
    // state 0 is always the start node
    // Particularly branching automatons can create lots of possible acceptable strings. limit to
    // the first 10K
    buildAcceptStringRecursive(automaton, 0, prefix, acceptedSequences, 10000);
    return acceptedSequences;
  }*/ /*private void buildAcceptStringRecursive(
      Automaton automaton,
      int state,
      LinkedList<Integer> prefix,
      List<LinkedList<Integer>> acceptedSequences,
      int limit) {
    if (acceptedSequences.size() == limit) {
      return;
    }
    if (automaton.isAccept(state)) {
      acceptedSequences.add(new LinkedList<>(prefix));
      return;
    }
    int numTransitions = automaton.getNumTransitions(state);
    Transition transition = new Transition();
    for (int i = 0; i < numTransitions; i++) {
      automaton.getTransition(state, i, transition);
      // min and max are the same transitions made from TokenStreamToAutomaton
      prefix.addLast(transition.min);
      buildAcceptStringRecursive(automaton, transition.dest, prefix, acceptedSequences, limit);
      prefix.removeLast();
    }
  }

  private void checkAcceptStrings(List<LinkedList<Integer>> acceptSequence, Automaton automaton) {
    for (LinkedList<Integer> acceptString : acceptSequence) {
      assertTrue(
          "String did not lead to accept state " + acceptString,
          recursivelyValidateWithHoles(acceptString, 0, automaton));
    }
  }

  private boolean recursivelyValidateWithHoles(
      LinkedList<Integer> acceptSequence, int state, Automaton automaton) {
    if (acceptSequence.isEmpty()) {
      return automaton.isAccept(state);
    }

    Integer curr = acceptSequence.pop();
    int numTransitions = automaton.getNumTransitions(state);
    Transition transition = new Transition();

    boolean accept = false;
    // Automaton can be NFA, so we need to check all matching transitions
    for (int i = 0; i < numTransitions; i++) {
      automaton.getTransition(state, i, transition);
      if (transition.min <= curr && transition.max >= curr) {
        accept = recursivelyValidateWithHoles(acceptSequence, transition.dest, automaton);
        // Factoring in flattened graphs the space covered by a hole may be bigger in the flattened
        // graph.
        // Try consuming more steps with holes.
        if (accept == false
            && transition.min == TokenStreamToAutomaton.HOLE
            && transition.max == TokenStreamToAutomaton.HOLE) {
          acceptSequence.push(TokenStreamToAutomaton.HOLE);
          acceptSequence.push(TokenStreamToAutomaton.POS_SEP);
          accept = recursivelyValidateWithHoles(acceptSequence, transition.dest, automaton);
          acceptSequence.pop();
          acceptSequence.pop();
        }
      } else if (transition.min == TokenStreamToAutomaton.HOLE
          && transition.max == TokenStreamToAutomaton.HOLE
          && automaton.getNumTransitions(transition.dest) > 0) {
        //consume multiple holes in the automaton
        // clear POS_INC
        automaton.getTransition(transition.dest, 0, transition);
        acceptSequence.push(curr);
        accept = recursivelyValidateWithHoles(acceptSequence, transition.dest, automaton);
        acceptSequence.pop();
      } else if(curr == TokenStreamToAutomaton.HOLE) {
        //consume non-holes in the automaton with holes
        while (transition.min != TokenStreamToAutomaton.POS_SEP
                && automaton.getNumTransitions(transition.dest) > 0) {
          automaton.getTransition(transition.dest, 0, transition);
        }
        acceptSequence.push(curr);
        accept = recursivelyValidateWithHoles(acceptSequence, transition.dest, automaton);
        acceptSequence.pop();
      }
      if (accept) {
        break;
      }
    }
    // Flatten graph filter will remove side paths that are only Holes. Gaps may also change size as
    // graph is flattened.
    // Traverse over them if curr is a hole to make sure the gap is kept
    if (accept == false && curr == TokenStreamToAutomaton.HOLE && acceptSequence.size() > 0) {
      // get rid of the separator
      acceptSequence.pop();

      for (int i = 0; i < numTransitions; i++) {
        automaton.getTransition(state, i, transition);
        //advance to the next POS_SEP in automaton
        while (transition.min != TokenStreamToAutomaton.POS_SEP
            && automaton.getNumTransitions(transition.dest) > 0) {
          automaton.getTransition(transition.dest, 0, transition);
        }
        accept = recursivelyValidateWithHoles(acceptSequence, transition.dest, automaton);
        if (accept) {
          break;
        }
      }

      // might be multiple holes squashed under a one step path. Try burning remaining holes
      if (accept == false) {
        accept = recursivelyValidateWithHoles(acceptSequence, state, automaton);
      }

      acceptSequence.push(TokenStreamToAutomaton.POS_SEP);
    }
    acceptSequence.push(curr);
    return accept;
  } */ // NOTE: TestSynonymGraphFilter's testRandomSyns also tests FlattenGraphFilter
}
