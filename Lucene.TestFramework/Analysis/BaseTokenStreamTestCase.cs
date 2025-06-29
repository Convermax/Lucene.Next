using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Tests.Util.Automaton;
using Lucene.Util;
using Lucene.Util.Automaton;
using Lucene.Util.Fst;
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

namespace Lucene.Tests.Analysis;
public abstract class BaseTokenStreamTestCase : LuceneTestCase
{
    // some helpers to test Analyzers and TokenStreams:
    /// <summary>
    /// Attribute that records if it was cleared or not. This is used for testing that
    /// clearAttributes() was called correctly.
    /// </summary>
    public interface CheckClearAttributesAttribute : Lucene.Util.Attribute
    {
        bool GetAndResetClearCalled();
    }

    /// <summary>
    /// Attribute that records if it was cleared or not. This is used for testing that
    /// clearAttributes() was called correctly.
    /// </summary>
    public sealed class CheckClearAttributesAttributeImpl : AttributeImpl, CheckClearAttributesAttribute
    {
        private bool clearCalled = false;
        public bool GetAndResetClearCalled()
        {
            try
            {
                return clearCalled;
            }
            finally
            {
                clearCalled = false;
            }
        }

        public override void Clear()
        {
            clearCalled = true;
        }

        public override bool Equals(object other)
        {
            return (other is CheckClearAttributesAttributeImpl && ((CheckClearAttributesAttributeImpl)(other)).clearCalled == this.clearCalled);
        }

        public override int GetHashCode()
        {
            return 76137213 ^ clearCalled.GetHashCode();
        }

        public override void CopyTo(AttributeImpl target)
        {
            target.Clear();
        }

        public override void ReflectWith(AttributeReflector reflector)
        {
            reflector(typeof(CheckClearAttributesAttribute), "clearCalled", clearCalled);
        }
    }

    // graphOffsetsAreCorrect validates:
    //   - graph offsets are correct (all tokens leaving from
    //     pos X have the same startOffset; all tokens
    //     arriving to pos Y have the same endOffset)
    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] startOffsets, int[] endOffsets, string[] types, int[] posIncrements, int[] posLengths, int? finalOffset, int? finalPosInc, bool[] keywordAtts, bool graphOffsetsAreCorrect, byte[][] payloads, int[] flags, float[] boost)
    {
        AssertNotNull(output);
        CheckClearAttributesAttribute checkClearAtt = ts.AddAttribute<CheckClearAttributesAttribute>(typeof(CheckClearAttributesAttribute));
        CharTermAttribute termAtt = null;
        if (output.Length > 0)
        {
            AssertTrue("has no CharTermAttribute", ts.HasAttribute(typeof(CharTermAttribute)));
            termAtt = ts.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            // every UTF-16 character-based TokenStream MUST provide a TermToBytesRefAttribute,
            // implemented by same instance like the CharTermAttribute:
            AssertTrue("has no TermToBytesRefAttribute", ts.HasAttribute(typeof(TermToBytesRefAttribute)));
            TermToBytesRefAttribute bytesAtt = ts.GetAttribute<TermToBytesRefAttribute>(typeof(TermToBytesRefAttribute));
            // ConcatenateGraphFilter has some tricky logic violating this. We have an extra assert there:
            if (!Objects.Equals(bytesAtt.GetType().GetSimpleName(), "BytesRefBuilderTermAttributeImpl"))
            {
                AssertSame<Lucene.Util.Attribute>("TermToBytesRefAttribute must be implemented by same instance", termAtt, bytesAtt);
            }
        }

        OffsetAttribute offsetAtt = null;
        if (startOffsets != null || endOffsets != null || finalOffset != null)
        {
            AssertTrue("has no OffsetAttribute", ts.HasAttribute(typeof(OffsetAttribute)));
            offsetAtt = ts.GetAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        }

        TypeAttribute typeAtt = null;
        if (types != null)
        {
            AssertTrue("has no TypeAttribute", ts.HasAttribute(typeof(TypeAttribute)));
            typeAtt = ts.GetAttribute<TypeAttribute>(typeof(TypeAttribute));
        }

        PositionIncrementAttribute posIncrAtt = null;
        if (posIncrements != null || finalPosInc != null)
        {
            AssertTrue("has no PositionIncrementAttribute", ts.HasAttribute(typeof(PositionIncrementAttribute)));
            posIncrAtt = ts.GetAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        }

        PositionLengthAttribute posLengthAtt = null;
        if (posLengths != null)
        {
            AssertTrue("has no PositionLengthAttribute", ts.HasAttribute(typeof(PositionLengthAttribute)));
            posLengthAtt = ts.GetAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
        }

        KeywordAttribute keywordAtt = null;
        if (keywordAtts != null)
        {
            AssertTrue("has no KeywordAttribute", ts.HasAttribute(typeof(KeywordAttribute)));
            keywordAtt = ts.GetAttribute<KeywordAttribute>(typeof(KeywordAttribute));
        }

        PayloadAttribute payloadAtt = null;
        if (payloads != null)
        {
            AssertTrue("has no PayloadAttribute", ts.HasAttribute(typeof(PayloadAttribute)));
            payloadAtt = ts.GetAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        }

        Lucene.Analysis.Tokenattributes.FlagsAttribute flagsAtt = null;
        if (flags != null)
        {
            AssertTrue("has no FlagsAttribute", ts.HasAttribute(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute)));
            flagsAtt = ts.GetAttribute<Lucene.Analysis.Tokenattributes.FlagsAttribute>(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute));
        }

        BoostAttribute boostAtt = null;
        if (boost != null)
        {
            AssertTrue("has no BoostAttribute", ts.HasAttribute(typeof(BoostAttribute)));
            boostAtt = ts.GetAttribute<BoostAttribute>(typeof(BoostAttribute));
        }

        // Maps position to the start/end offset:
        Dictionary<int, int> posToStartOffset = new Dictionary<int, int>();
        Dictionary<int, int> posToEndOffset = new Dictionary<int, int>();
        ts.Reset();
        int pos = -1;
        int lastStartOffset = 0;
        for (int i = 0; i < output.Length; i++)
        {
            // extra safety to enforce, that the state is not preserved and also assign bogus values
            ts.ClearAttributes();
            termAtt.SetEmpty().Append("bogusTerm");
            if (offsetAtt != null)
                offsetAtt.SetOffset(14584724, 24683243);
            if (typeAtt != null)
                typeAtt.SetType("bogusType");
            if (posIncrAtt != null)
                posIncrAtt.SetPositionIncrement(45987657);
            if (posLengthAtt != null)
                posLengthAtt.SetPositionLength(45987653);
            if (keywordAtt != null)
                keywordAtt.SetKeyword((i & 1) == 0);
            if (payloadAtt != null)
                payloadAtt.SetPayload(new BytesRef(new byte[] { 0x00,unchecked((byte)-0x21), 0x12, unchecked((byte)-0x43), 0x24 }));
            // all 1's
            if (flagsAtt != null)
                flagsAtt.SetFlags(~0);
            if (boostAtt != null)
                boostAtt.SetBoost(-1F);
            // reset it, because we called clearAttribute() before
            checkClearAtt.GetAndResetClearCalled();
            AssertTrue("token " + i + " does not exist", ts.IncrementToken());
            AssertTrue("clearAttributes() was not called correctly in TokenStream chain at token " + i, checkClearAtt.GetAndResetClearCalled());
            AssertEquals("term " + i, output[i], termAtt.ToString());
            if (startOffsets != null)
            {
                AssertEquals("startOffset " + i + " term=" + termAtt, startOffsets[i], offsetAtt.StartOffset());
            }

            if (endOffsets != null)
            {
                AssertEquals("endOffset " + i + " term=" + termAtt, endOffsets[i], offsetAtt.EndOffset());
            }

            if (types != null)
            {
                AssertEquals("type " + i + " term=" + termAtt, types[i], typeAtt.Type());
            }

            if (posIncrements != null)
            {
                AssertEquals("posIncrement " + i + " term=" + termAtt, posIncrements[i], posIncrAtt.GetPositionIncrement());
            }

            if (posLengths != null)
            {
                AssertEquals("posLength " + i + " term=" + termAtt, posLengths[i], posLengthAtt.GetPositionLength());
            }

            if (keywordAtts != null)
            {
                AssertEquals("keywordAtt " + i + " term=" + termAtt, keywordAtts[i], keywordAtt.IsKeyword());
            }

            if (flagsAtt != null)
            {
                AssertEquals("flagsAtt " + i + " term=" + termAtt, flags[i], flagsAtt.GetFlags());
            }

            if (boostAtt != null)
            {
                AssertEquals("boostAtt " + i + " term=" + termAtt, boost[i], boostAtt.GetBoost(), 0.001);
            }

            if (payloads != null)
            {
                if (payloads[i] != null)
                {
                    AssertEquals("payloads " + i, new BytesRef(payloads[i]), payloadAtt.GetPayload());
                }
                else
                {
                    AssertNull("payloads " + i, payloads[i]);
                }
            }

            if (posIncrAtt != null)
            {
                if (i == 0)
                {
                    AssertTrue("first posIncrement must be >= 1", posIncrAtt.GetPositionIncrement() >= 1);
                }
                else
                {
                    AssertTrue("posIncrement must be >= 0", posIncrAtt.GetPositionIncrement() >= 0);
                }
            }

            if (posLengthAtt != null)
            {
                AssertTrue("posLength must be >= 1; got: " + posLengthAtt.GetPositionLength(), posLengthAtt.GetPositionLength() >= 1);
            }

            // we can enforce some basic things about a few attributes even if the caller doesn't check:
            if (offsetAtt != null)
            {
                int startOffset = offsetAtt.StartOffset();
                int endOffset = offsetAtt.EndOffset();
                if (finalOffset != null)
                {
                    AssertTrue("startOffset (= " + startOffset + ") must be <= finalOffset (= " + finalOffset + ") term=" + termAtt, startOffset <= finalOffset.IntValue());
                    AssertTrue("endOffset must be <= finalOffset: got endOffset=" + endOffset + " vs finalOffset=" + finalOffset.IntValue() + " term=" + termAtt, endOffset <= finalOffset.IntValue());
                }

                AssertTrue("offsets must not go backwards startOffset=" + startOffset + " is < lastStartOffset=" + lastStartOffset + " term=" + termAtt, offsetAtt.StartOffset() >= lastStartOffset);
                lastStartOffset = offsetAtt.StartOffset();
                if (graphOffsetsAreCorrect && posLengthAtt != null && posIncrAtt != null)
                {
                    // Validate offset consistency in the graph, ie
                    // all tokens leaving from a certain pos have the
                    // same startOffset, and all tokens arriving to a
                    // certain pos have the same endOffset:
                    int posInc = posIncrAtt.GetPositionIncrement();
                    pos += posInc;
                    int posLength = posLengthAtt.GetPositionLength();
                    if (!posToStartOffset.ContainsKey(pos))
                    {
                        // First time we've seen a token leaving from this position:
                        posToStartOffset.Put(pos, startOffset); // System.out.println("  + s " + pos + " -> " + startOffset);
                    }
                    else
                    {
                        // We've seen a token leaving from this position
                        // before; verify the startOffset is the same:
                        // System.out.println("  + vs " + pos + " -> " + startOffset);
                        AssertEquals(i + " inconsistent startOffset: pos=" + pos + " posLen=" + posLength + " token=" + termAtt, posToStartOffset[pos], startOffset);
                    }

                    int endPos = pos + posLength;
                    if (!posToEndOffset.ContainsKey(endPos))
                    {
                        // First time we've seen a token arriving to this position:
                        posToEndOffset.Put(endPos, endOffset); // System.out.println("  + e " + endPos + " -> " + endOffset);
                    }
                    else
                    {
                        // We've seen a token arriving to this position
                        // before; verify the endOffset is the same:
                        // System.out.println("  + ve " + endPos + " -> " + endOffset);
                        AssertEquals("inconsistent endOffset " + i + " pos=" + pos + " posLen=" + posLength + " token=" + termAtt, posToEndOffset[endPos], endOffset);
                    }
                }
            }
        }

        if (ts.IncrementToken())
        {
            Fail("TokenStream has more tokens than expected (expected count=" + output.Length + "); extra token=" + ts.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute)));
        }

        // repeat our extra safety checks for end()
        ts.ClearAttributes();
        if (termAtt != null)
            termAtt.SetEmpty().Append("bogusTerm");
        if (offsetAtt != null)
            offsetAtt.SetOffset(14584724, 24683243);
        if (typeAtt != null)
            typeAtt.SetType("bogusType");
        if (posIncrAtt != null)
            posIncrAtt.SetPositionIncrement(45987657);
        if (posLengthAtt != null)
            posLengthAtt.SetPositionLength(45987653);
        if (keywordAtt != null)
            keywordAtt.SetKeyword(true);
        if (payloadAtt != null)
            payloadAtt.SetPayload(new BytesRef(new byte[] { 0x00, unchecked((byte)-0x21), 0x12, unchecked((byte)-0x43), 0x24 }));
        // all 1's
        if (flagsAtt != null)
            flagsAtt.SetFlags(~0);
        if (boostAtt != null)
            boostAtt.SetBoost(-1);
        // reset it, because we called clearAttribute() before
        checkClearAtt.GetAndResetClearCalled();
        ts.End();
        AssertTrue("super.end()/clearAttributes() was not called correctly in end()", checkClearAtt.GetAndResetClearCalled());
        if (finalOffset != null)
        {
            AssertEquals("finalOffset", finalOffset.IntValue(), offsetAtt.EndOffset());
        }

        if (offsetAtt != null)
        {
            AssertTrue("finalOffset must be >= 0", offsetAtt.EndOffset() >= 0);
        }

        if (finalPosInc != null)
        {
            AssertEquals("finalPosInc", finalPosInc.IntValue(), posIncrAtt.GetPositionIncrement());
        }

        ts.Dispose();
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] startOffsets, int[] endOffsets, string[] types, int[] posIncrements, int[] posLengths, int? finalOffset, int? finalPosInc, bool[] keywordAtts, bool graphOffsetsAreCorrect, byte[][] payloads, int[] flags)
    {
        AssertTokenStreamContents(ts, output, startOffsets, endOffsets, types, posIncrements, posLengths, finalOffset, finalPosInc, keywordAtts, graphOffsetsAreCorrect, payloads, flags, null);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] startOffsets, int[] endOffsets, string[] types, int[] posIncrements, int[] posLengths, int? finalOffset, bool[] keywordAtts, bool graphOffsetsAreCorrect)
    {
        AssertTokenStreamContents(ts, output, startOffsets, endOffsets, types, posIncrements, posLengths, finalOffset, keywordAtts, graphOffsetsAreCorrect, null);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] startOffsets, int[] endOffsets, string[] types, int[] posIncrements, int[] posLengths, int? finalOffset, bool[] keywordAtts, bool graphOffsetsAreCorrect, float[] boost)
    {
        AssertTokenStreamContents(ts, output, startOffsets, endOffsets, types, posIncrements, posLengths, finalOffset, null, keywordAtts, graphOffsetsAreCorrect, null, null, boost);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] startOffsets, int[] endOffsets, string[] types, int[] posIncrements, int[] posLengths, int? finalOffset, int? finalPosInc, bool[] keywordAtts, bool graphOffsetsAreCorrect, byte[][] payloads)
    {
        AssertTokenStreamContents(ts, output, startOffsets, endOffsets, types, posIncrements, posLengths, finalOffset, finalPosInc, keywordAtts, graphOffsetsAreCorrect, payloads, null, null);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] startOffsets, int[] endOffsets, string[] types, int[] posIncrements, int[] posLengths, int? finalOffset, bool graphOffsetsAreCorrect, float[] boost)
    {
        AssertTokenStreamContents(ts, output, startOffsets, endOffsets, types, posIncrements, posLengths, finalOffset, null, graphOffsetsAreCorrect, boost);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] startOffsets, int[] endOffsets, string[] types, int[] posIncrements, int[] posLengths, int? finalOffset, bool graphOffsetsAreCorrect)
    {
        AssertTokenStreamContents(ts, output, startOffsets, endOffsets, types, posIncrements, posLengths, finalOffset, null, graphOffsetsAreCorrect, null);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] startOffsets, int[] endOffsets, string[] types, int[] posIncrements, int[] posLengths, int? finalOffset)
    {
        AssertTokenStreamContents(ts, output, startOffsets, endOffsets, types, posIncrements, posLengths, finalOffset, true);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] startOffsets, int[] endOffsets, string[] types, int[] posIncrements, int[] posLengths, int? finalOffset, float[] boost)
    {
        AssertTokenStreamContents(ts, output, startOffsets, endOffsets, types, posIncrements, posLengths, finalOffset, true, boost);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] startOffsets, int[] endOffsets, string[] types, int[] posIncrements, int finalOffset)
    {
        AssertTokenStreamContents(ts, output, startOffsets, endOffsets, types, posIncrements, null, finalOffset);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] startOffsets, int[] endOffsets, string[] types, int[] posIncrements)
    {
        AssertTokenStreamContents(ts, output, startOffsets, endOffsets, types, posIncrements, null, null);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] startOffsets, int[] endOffsets, string[] types, int[] posIncrements, int[] posLengths)
    {
        AssertTokenStreamContents(ts, output, startOffsets, endOffsets, types, posIncrements, posLengths, null);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output)
    {
        AssertTokenStreamContents(ts, output, null, null, null, null, null, null);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, string[] types)
    {
        AssertTokenStreamContents(ts, output, null, null, types, null, null, null);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] posIncrements)
    {
        AssertTokenStreamContents(ts, output, null, null, null, posIncrements, null, null);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] startOffsets, int[] endOffsets)
    {
        AssertTokenStreamContents(ts, output, startOffsets, endOffsets, null, null, null, null);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] startOffsets, int[] endOffsets, int? finalOffset)
    {
        AssertTokenStreamContents(ts, output, startOffsets, endOffsets, null, null, null, finalOffset);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] startOffsets, int[] endOffsets, int[] posIncrements)
    {
        AssertTokenStreamContents(ts, output, startOffsets, endOffsets, null, posIncrements, null, null);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] startOffsets, int[] endOffsets, int[] posIncrements, int finalOffset)
    {
        AssertTokenStreamContents(ts, output, startOffsets, endOffsets, null, posIncrements, null, finalOffset);
    }

    public static void AssertTokenStreamContents(TokenStream ts, string[] output, int[] startOffsets, int[] endOffsets, int[] posIncrements, int[] posLengths, int finalOffset)
    {
        AssertTokenStreamContents(ts, output, startOffsets, endOffsets, null, posIncrements, posLengths, finalOffset);
    }

    public static void AssertAnalyzesTo(Analyzer a, string input, string[] output, int[] startOffsets, int[] endOffsets, string[] types, int[] posIncrements)
    {
        AssertTokenStreamContents(a.TokenStream("dummy", input), output, startOffsets, endOffsets, types, posIncrements, null, input.Length);
        CheckResetException(a, input);
        CheckAnalysisConsistency(Random(), a, true, input);
    }

    public static void AssertAnalyzesTo(Analyzer a, string input, string[] output, int[] startOffsets, int[] endOffsets, string[] types, int[] posIncrements, int[] posLengths)
    {
        AssertAnalyzesTo(a, input, output, startOffsets, endOffsets, types, posIncrements, posLengths, null);
    }

    public static void AssertAnalyzesTo(Analyzer a, string input, string[] output, int[] startOffsets, int[] endOffsets, string[] types, int[] posIncrements, int[] posLengths, float[] boost)
    {
        AssertTokenStreamContents(a.TokenStream("dummy", input), output, startOffsets, endOffsets, types, posIncrements, posLengths, input.Length, boost);
        CheckResetException(a, input);
        CheckAnalysisConsistency(Random(), a, true, input);
    }

    public static void AssertAnalyzesTo(Analyzer a, string input, string[] output, int[] startOffsets, int[] endOffsets, string[] types, int[] posIncrements, int[] posLengths, bool graphOffsetsAreCorrect)
    {
        AssertTokenStreamContents(a.TokenStream("dummy", input), output, startOffsets, endOffsets, types, posIncrements, posLengths, input.Length, graphOffsetsAreCorrect);
        CheckResetException(a, input);
        CheckAnalysisConsistency(Random(), a, true, input, graphOffsetsAreCorrect);
    }

    public static void AssertAnalyzesTo(Analyzer a, string input, string[] output, int[] startOffsets, int[] endOffsets, string[] types, int[] posIncrements, int[] posLengths, bool graphOffsetsAreCorrect, byte[][] payloads)
    {
        AssertTokenStreamContents(a.TokenStream("dummy", input), output, startOffsets, endOffsets, types, posIncrements, posLengths, input.Length, null, null, graphOffsetsAreCorrect, payloads);
        CheckResetException(a, input);
        CheckAnalysisConsistency(Random(), a, true, input, graphOffsetsAreCorrect);
    }

    public static void AssertAnalyzesTo(Analyzer a, string input, string[] output)
    {
        AssertAnalyzesTo(a, input, output, null, null, null, null, null);
    }

    public static void AssertAnalyzesTo(Analyzer a, string input, string[] output, string[] types)
    {
        AssertAnalyzesTo(a, input, output, null, null, types, null, null);
    }

    public static void AssertAnalyzesTo(Analyzer a, string input, string[] output, int[] posIncrements)
    {
        AssertAnalyzesTo(a, input, output, null, null, null, posIncrements, null);
    }

    public static void AssertAnalyzesToPositions(Analyzer a, string input, string[] output, int[] posIncrements, int[] posLengths)
    {
        AssertAnalyzesTo(a, input, output, null, null, null, posIncrements, posLengths);
    }

    public static void AssertAnalyzesToPositions(Analyzer a, string input, string[] output, string[] types, int[] posIncrements, int[] posLengths)
    {
        AssertAnalyzesTo(a, input, output, null, null, types, posIncrements, posLengths);
    }

    public static void AssertAnalyzesTo(Analyzer a, string input, string[] output, int[] startOffsets, int[] endOffsets)
    {
        AssertAnalyzesTo(a, input, output, startOffsets, endOffsets, null, null, null);
    }

    public static void AssertAnalyzesTo(Analyzer a, string input, string[] output, int[] startOffsets, int[] endOffsets, int[] posIncrements)
    {
        AssertAnalyzesTo(a, input, output, startOffsets, endOffsets, null, posIncrements, null);
    }

    public static void CheckResetException(Analyzer a, string input)
    {
        TokenStream ts = a.TokenStream("bogus", input);
        try
        {
            if (ts.IncrementToken())
            {
                // System.out.println(ts.reflectAsString(false));
                Fail("didn't get expected exception when reset() not called");
            }
        }
        catch (InvalidOperationException _)
        {
        }
        catch (Exception unexpected)
        {
            unexpected.PrintStackTrace(DummySystem.err);
            Fail("got wrong exception when reset() not called: " + unexpected);
        }
        finally
        {
            // consume correctly
            ts.Reset();
            while (ts.IncrementToken())
            {
            }

            ts.End();
            ts.Dispose();
        }

        // check for a missing close()
        ts = a.TokenStream("bogus", input);
        ts.Reset();
        while (ts.IncrementToken())
        {
        }

        ts.End();
        try
        {
            ts = a.TokenStream("bogus", input);
            Fail("didn't get expected exception when close() not called");
        }
        catch (InvalidOperationException _)
        {
        }
        finally
        {
            ts.Dispose();
        }
    }

    public static void CheckOneTerm(Analyzer a, string input, string expected)
    {
        AssertAnalyzesTo(a, input, new string[] { expected });
    }

    /// <summary>
    /// utility method for blasting tokenstreams with data to make sure they don't do anything crazy
    /// </summary>
    public static void CheckRandomData(Random random, Analyzer a, int iterations)
    {
        CheckRandomData(random, a, iterations, 20, false, true);
    }

    /// <summary>
    /// utility method for blasting tokenstreams with data to make sure they don't do anything crazy
    /// </summary>
    public static void CheckRandomData(Random random, Analyzer a, int iterations, int maxWordLength)
    {
        CheckRandomData(random, a, iterations, maxWordLength, false, true);
    }

    /// <summary>
    /// utility method for blasting tokenstreams with data to make sure they don't do anything crazy
    /// </summary>
    /// <param name = "simple">true if only ascii strings will be used (try to avoid)</param>
    public static void CheckRandomData(Random random, Analyzer a, int iterations, bool simple)
    {
        CheckRandomData(random, a, iterations, 20, simple, true);
    }

    /// <summary>
    /// Asserts that the given stream has expected number of tokens.
    /// </summary>
    public static void AssertStreamHasNumberOfTokens(TokenStream ts, int expectedCount)
    {
        ts.Reset();
        int count = 0;
        while (ts.IncrementToken())
        {
            count++;
        }

        ts.End();
        AssertEquals("wrong number of tokens", expectedCount, count);
    }

    internal class AnalysisThread : ThreadWrapper
    {
        internal readonly int iterations;
        internal readonly int maxWordLength;
        internal readonly long seed;
        internal readonly Analyzer a;
        internal readonly bool useCharFilter;
        internal readonly bool simple;
        internal readonly bool graphOffsetsAreCorrect;
        internal readonly RandomIndexWriter iw;
        internal readonly CountDownLatch latch;
        // NOTE: not volatile because we don't want the tests to
        // add memory barriers (ie alter how threads
        // interact)... so this is just "best effort":
        public bool failed;
        internal AnalysisThread(long seed, CountDownLatch latch, Analyzer a, int iterations, int maxWordLength, bool useCharFilter, bool simple, bool graphOffsetsAreCorrect, RandomIndexWriter iw)
        {
            this.seed = seed;
            this.a = a;
            this.iterations = iterations;
            this.maxWordLength = maxWordLength;
            this.useCharFilter = useCharFilter;
            this.simple = simple;
            this.graphOffsetsAreCorrect = graphOffsetsAreCorrect;
            this.iw = iw;
            this.latch = latch;
        }

        public override void Run()
        {
            bool success = false;
            try
            {
                latch.Await();
                // see the part in checkRandomData where it replays the same text again
                // to verify reproducability/reuse: hopefully this would catch thread hazards.
                CheckRandomData(new Random((int)seed), a, iterations, maxWordLength, useCharFilter, simple, graphOffsetsAreCorrect, iw);
                success = true;
            }
            catch (Exception e)
            {
                Rethrow.DoRethrow(e);
            }
            finally
            {
                failed = !success;
            }
        }
    }

    public static void CheckRandomData(Random random, Analyzer a, int iterations, int maxWordLength, bool simple)
    {
        CheckRandomData(random, a, iterations, maxWordLength, simple, true);
    }

    public static void CheckRandomData(Random random, Analyzer a, int iterations, int maxWordLength, bool simple, bool graphOffsetsAreCorrect)
    {
        CheckResetException(a, "best effort");
        long seed = random.NextLong();
        bool useCharFilter = random.NextBoolean();
        Lucene.Store.Directory dir = null;
        RandomIndexWriter iw = null;
        string postingsFormat = TestUtil.GetPostingsFormat("dummy");
        bool codecOk = iterations * maxWordLength < 100000 && !(postingsFormat.Equals("SimpleText"));
        if (Rarely(random) && codecOk)
        {
            dir = NewFSDirectory(CreateTempDir("bttc"));
            iw = new RandomIndexWriter(new Random((int)seed), dir, a);
        }

        bool success = false;
        try
        {
            CheckRandomData(new Random((int)seed), a, iterations, maxWordLength, useCharFilter, simple, graphOffsetsAreCorrect, iw);
            // now test with multiple threads: note we do the EXACT same thing we did before in each
            // thread,
            // so this should only really fail from another thread if it's an actual thread problem
            int numThreads = TestUtil.NextInt(random, 2, 4);
            CountDownLatch startingGun = new CountDownLatch(1);
            AnalysisThread[] threads = new AnalysisThread[numThreads];
            for (int i = 0; i < threads.Length; i++)
            {
                threads[i] = new AnalysisThread(seed, startingGun, a, iterations, maxWordLength, useCharFilter, simple, graphOffsetsAreCorrect, iw);
            }

            for (int i = 0; i < threads.Length; i++)
            {
                threads[i].Start();
            }

            startingGun.CountDown();
            for (int i = 0; i < threads.Length; i++)
            {
                try
                {
                    threads[i].Join();
                }
                catch (System.Threading.ThreadInterruptedException e)
                {
                    throw new Exception(nameof(System.Threading.ThreadInterruptedException), e);
                }
            }

            for (int i = 0; i < threads.Length; i++)
            {
                if (threads[i].failed)
                {
                    throw new Exception("some thread(s) failed");
                }
            }

            if (iw != null)
            {
                iw.Dispose();
            }

            success = true;
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(dir);
            }
            else
            {
                // checkindex
                IOUtils.CloseWhileHandlingException(dir);
            }
        }
    }

    private static void CheckRandomData(Random random, Analyzer a, int iterations, int maxWordLength, bool useCharFilter, bool simple, bool graphOffsetsAreCorrect, RandomIndexWriter iw)
    {
        Lucene.Document.Document doc = null;
        Lucene.Document.Field field = null, currentField = null;
        System.IO.StringReader bogus = new System.IO.StringReader("");
        if (iw != null)
        {
            doc = new Lucene.Document.Document();
            FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
            if (random.NextBoolean())
            {
                ft.SetStoreTermVectors(true);
                ft.SetStoreTermVectorOffsets(random.NextBoolean());
                ft.SetStoreTermVectorPositions(random.NextBoolean());
                if (ft.StoreTermVectorPositions())
                {
                    ft.SetStoreTermVectorPayloads(random.NextBoolean());
                }
            }

            if (random.NextBoolean())
            {
                ft.SetOmitNorms(true);
            }

            switch (random.NextInt(4))
            {
                case 0:
                    ft.SetIndexOptions(IndexOptions.DOCS);
                    break;
                case 1:
                    ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
                    break;
                case 2:
                    ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
                    break;
                default:
                    ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
                    break;
            }

            currentField = field = new Lucene.Document.Field("dummy", bogus, ft);
            doc.Add(currentField);
        }

        for (int i = 0; i < iterations; i++)
        {
            string text = TestUtil.RandomAnalysisString(random, maxWordLength, simple);
            try
            {
                CheckAnalysisConsistency(random, a, useCharFilter, text, graphOffsetsAreCorrect, currentField);
                if (iw != null)
                {
                    if (random.NextInt(7) == 0)
                    {
                        // pile up a multivalued field
                        IndexableFieldType ft = field.FieldType();
                        currentField = new Lucene.Document.Field("dummy", bogus, ft);
                        doc.Add(currentField);
                    }
                    else
                    {
                        iw.AddDocument(doc);
                        if (doc.GetFields().Count > 1)
                        {
                            // back to 1 field
                            currentField = field;
                            doc.RemoveFields("dummy");
                            doc.Add(currentField);
                        }
                    }
                }
            }
            catch (Exception t)
            {
                // TODO: really we should pass a random seed to
                // checkAnalysisConsistency then print it here too:
                DummySystem.err.Println("TEST FAIL: useCharFilter=" + useCharFilter + " text='" + Escape(text) + "'");
                Rethrow.DoRethrow(t);
            }
        }
    }

    public static string Escape(string s)
    {
        int charUpto = 0;
        StringBuilder sb = new StringBuilder();
        while (charUpto < s.Length)
        {
            int c = s.CharAt(charUpto);
            if (c == 0xa)
            {
                // Strangely, you cannot put \ u000A into Java
                // sources (not in a comment nor a string
                // constant)...:
                sb.Append("\\n");
            }
            else if (c == 0xd)
            {
                // ... nor \ u000D:
                sb.Append("\\r");
            }
            else if (c == '"')
            {
                sb.Append("\\\"");
            }
            else if (c == '\\')
            {
                sb.Append("\\\\");
            }
            else if (c >= 0x20 && c < 0x80)
            {
                sb.Append((char)(c));
            }
            else
            {
                // TODO: we can make ascii easier to read if we
                // don't escape...
                sb.Append(String.Format(Locale.ROOT, "\\u%04x", c));
            }

            charUpto++;
        }

        return sb.ToString();
    }

    public static void CheckAnalysisConsistency(Random random, Analyzer a, bool useCharFilter, string text)
    {
        CheckAnalysisConsistency(random, a, useCharFilter, text, true);
    }

    public static void CheckAnalysisConsistency(Random random, Analyzer a, bool useCharFilter, string text, bool graphOffsetsAreCorrect)
    {
        CheckAnalysisConsistency(random, a, useCharFilter, text, graphOffsetsAreCorrect, null);
    }

    private static void CheckAnalysisConsistency(Random random, Analyzer a, bool useCharFilter, string text, bool graphOffsetsAreCorrect, Lucene.Document.Field field)
    {
        if (VERBOSE)
        {
            DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": NOTE: BaseTokenStreamTestCase: get first token stream now text=" + text);
        }

        int remainder = random.NextInt(10);
        System.IO.TextReader reader = new System.IO.StringReader(text);
        TokenStream ts = a.TokenStream("dummy", useCharFilter ? new MockCharFilter(reader, remainder) : reader);
        CharTermAttribute termAtt = ts.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        OffsetAttribute offsetAtt = ts.GetAttribute< OffsetAttribute>(typeof(OffsetAttribute));
        PositionIncrementAttribute posIncAtt = ts.GetAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        PositionLengthAttribute posLengthAtt = ts.GetAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
        TypeAttribute typeAtt = ts.GetAttribute<TypeAttribute>(typeof(TypeAttribute));
        IList<string> tokens = new List<string>();
        IList<string> types = new List<string>();
        IList<int> positions = new List<int>();
        IList<int> positionLengths = new List<int>();
        IList<int> startOffsets = new List<int>();
        IList<int> endOffsets = new List<int>();
        ts.Reset();
        // First pass: save away "correct" tokens
        while (ts.IncrementToken())
        {
            AssertNotNull("has no CharTermAttribute", termAtt);
            tokens.Add(termAtt.ToString());
            if (typeAtt != null)
                types.Add(typeAtt.Type());
            if (posIncAtt != null)
                positions.Add(posIncAtt.GetPositionIncrement());
            if (posLengthAtt != null)
                positionLengths.Add(posLengthAtt.GetPositionLength());
            if (offsetAtt != null)
            {
                startOffsets.Add(offsetAtt.StartOffset());
                endOffsets.Add(offsetAtt.EndOffset());
            }
        }

        ts.End();
        ts.Dispose();
        // verify reusing is "reproducible" and also get the normal tokenstream sanity checks
        if (!tokens.IsEmpty())
        {
            // KWTokenizer (for example) can produce a token
            // even when input is length 0:
            if (text.Length != 0)
            {
                // (Optional) second pass: do something evil:
                int evilness = random.NextInt(50);
                if (evilness == 17)
                {
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": NOTE: BaseTokenStreamTestCase: re-run analysis w/ exception");
                    }

                    MockReaderWrapper evilReader = new MockReaderWrapper(random, new System.IO.StringReader(text));
                    evilReader.ThrowExcAfterChar(random.NextInt(text.Length + 1));
                    reader = evilReader;
                    try
                    {
                        // NOTE: some Tokenizers go and read characters
                        // when you call .setReader(Reader), eg
                        // PatternTokenizer.  This is a bit
                        // iffy... (really, they should only
                        // pull from the Reader when you call
                        // .incremenToken(), I think?), but we
                        // currently allow it, so, we must call
                        // a.tokenStream inside the try since we may
                        // hit the exc on init:
                        ts = a.TokenStream("dummy", useCharFilter ? new MockCharFilter(reader, remainder) : reader);
                        ts.Reset();
                        while (ts.IncrementToken())
                        {
                        }

                        Fail("did not hit exception");
                    }
                    catch (Exception re)
                    {
                        AssertTrue(MockReaderWrapper.IsMyEvilException(re));
                    }

                    try
                    {
                        ts.End();
                    }
                    catch (InvalidOperationException ise)
                    {
                        // Catch & ignore MockTokenizer's
                        // anger...
                        if (ise.GetMessage().Contains("end() called in wrong state="))
                        {
                        }
                        else
                        {
                            throw ise;
                        }
                    }

                    ts.Dispose();
                }
                else if (evilness == 7)
                {
                    // Only consume a subset of the tokens:
                    int numTokensToRead = random.NextInt(tokens.Count);
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": NOTE: BaseTokenStreamTestCase: re-run analysis, only consuming " + numTokensToRead + " of " + tokens.Count + " tokens");
                    }

                    reader = new System.IO.StringReader(text);
                    ts = a.TokenStream("dummy", useCharFilter ? new MockCharFilter(reader, remainder) : reader);
                    ts.Reset();
                    for (int tokenCount = 0; tokenCount < numTokensToRead; tokenCount++)
                    {
                        AssertTrue(ts.IncrementToken());
                    }

                    try
                    {
                        ts.End();
                    }
                    catch (InvalidOperationException ise)
                    {
                        // Catch & ignore MockTokenizer's
                        // anger...
                        if (ise.GetMessage().Contains("end() called in wrong state="))
                        {
                        }
                        else
                        {
                            throw ise;
                        }
                    }

                    ts.Dispose();
                }
            }
        }

        if (VERBOSE)
        {
            DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": NOTE: BaseTokenStreamTestCase: re-run analysis; " + tokens.Count + " tokens");
        }

        reader = new System.IO.StringReader(text);
        long seed = random.NextLong();
        random = new Random((int)seed);
        if (random.NextInt(30) == 7)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": NOTE: BaseTokenStreamTestCase: using spoon-feed reader");
            }

            reader = new MockReaderWrapper(random, reader);
        }

        ts = a.TokenStream("dummy", useCharFilter ? new MockCharFilter(reader, remainder) : reader);
        if (typeAtt != null && posIncAtt != null && posLengthAtt != null && offsetAtt != null)
        {
            // offset + pos + posLength + type
            AssertTokenStreamContents(ts, tokens.ToArray<String[]>(), ToIntArray(startOffsets), ToIntArray(endOffsets), types.ToArray<String[]>(), ToIntArray(positions), ToIntArray(positionLengths), text.Length(), graphOffsetsAreCorrect);
        }
        else if (typeAtt != null && posIncAtt != null && offsetAtt != null)
        {
            // offset + pos + type
            AssertTokenStreamContents(ts, tokens.ToArray<String[]>(), ToIntArray(startOffsets), ToIntArray(endOffsets), types.ToArray<String[]>(), ToIntArray(positions), null, text.Length(), graphOffsetsAreCorrect);
        }
        else if (posIncAtt != null && posLengthAtt != null && offsetAtt != null)
        {
            // offset + pos + posLength
            AssertTokenStreamContents(ts, tokens.ToArray<String[]>(), ToIntArray(startOffsets), ToIntArray(endOffsets), null, ToIntArray(positions), ToIntArray(positionLengths), text.Length(), graphOffsetsAreCorrect);
        }
        else if (posIncAtt != null && offsetAtt != null)
        {
            // offset + pos
            AssertTokenStreamContents(ts, tokens.ToArray<String[]>(), ToIntArray(startOffsets), ToIntArray(endOffsets), null, ToIntArray(positions), null, text.Length(), graphOffsetsAreCorrect);
        }
        else if (offsetAtt != null)
        {
            // offset
            AssertTokenStreamContents(ts, tokens.ToArray<String[]>(), ToIntArray(startOffsets), ToIntArray(endOffsets), null, null, null, text.Length(), graphOffsetsAreCorrect);
        }
        else
        {
            // terms only
            AssertTokenStreamContents(ts, tokens.ToArray<String[]>());
        }

        a.Normalize("dummy", text);
        if (field != null)
        {
            reader = new System.IO.StringReader(text);
            random = new Random((int)seed);
            if (random.NextInt(30) == 7)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": NOTE: BaseTokenStreamTestCase: indexing using spoon-feed reader");
                }

                reader = new MockReaderWrapper(random, reader);
            }

            field.SetReaderValue(useCharFilter ? new MockCharFilter(reader, remainder) : reader);
        }
    }

    protected virtual string ToDot(Analyzer a, string inputText)
    {
        System.IO.StringWriter sw = new System.IO.StringWriter();
        TokenStream ts = a.TokenStream("field", inputText);
        ts.Reset();
        new TokenStreamToDot(inputText, ts, sw).ToDot();
        return sw.ToString();
    }

    protected virtual void ToDotFile(Analyzer a, string inputText, string localFileName)
    {
        TextWriter w = Files.NewBufferedWriter(new DirectoryInfo(localFileName), Encoding.UTF8);
        TokenStream ts = a.TokenStream("field", inputText);
        ts.Reset();
        new TokenStreamToDot(inputText, ts, w).ToDot();
        w.Dispose();
    }

    private static int[] ToIntArray(IList<int> list)
    {
        return list.Stream().MapToInt(v=>v).ToArray();
    }

    protected static MockTokenizer WhitespaceMockTokenizer(System.IO.TextReader input)
    {
        MockTokenizer mockTokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        mockTokenizer.SetReader(input);
        return mockTokenizer;
    }

    protected static MockTokenizer WhitespaceMockTokenizer(string input)
    {
        MockTokenizer mockTokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        mockTokenizer.SetReader(new System.IO.StringReader(input));
        return mockTokenizer;
    }

    protected static MockTokenizer KeywordMockTokenizer(System.IO.TextReader input)
    {
        MockTokenizer mockTokenizer = new MockTokenizer(MockTokenizer.KEYWORD, false);
        mockTokenizer.SetReader(input);
        return mockTokenizer;
    }

    protected static MockTokenizer KeywordMockTokenizer(string input)
    {
        MockTokenizer mockTokenizer = new MockTokenizer(MockTokenizer.KEYWORD, false);
        mockTokenizer.SetReader(new System.IO.StringReader(input));
        return mockTokenizer;
    }

    /// <summary>
    /// Returns a random AttributeFactory impl
    /// </summary>
    public static AttributeFactory NewAttributeFactory(Random random)
    {
        switch (random.NextInt(3))
        {
            case 0:
                return TokenStream.DEFAULT_TOKEN_ATTRIBUTE_FACTORY;
            case 1:
                return Token.TOKEN_ATTRIBUTE_FACTORY;
            case 2:
                return AttributeFactory.DEFAULT_ATTRIBUTE_FACTORY;
            default:
                throw new InvalidOperationException("Please fix the Random.nextInt() call above");
                break;
        }
    }

    /// <summary>
    /// Returns a random AttributeFactory impl
    /// </summary>
    public static AttributeFactory NewAttributeFactory()
    {
        return NewAttributeFactory(Random());
    }

    private static string ToString(HashSet<string> strings)
    {
        IList<string> stringsList = new List<string>(strings);
        Collections.Sort(stringsList);
        StringBuilder b = new StringBuilder();
        foreach (string s in stringsList)
        {
            b.Append("  ");
            b.Append(s);
            b.Append('\n');
        }

        return b.ToString();
    }

    /// <summary>
    /// Enumerates all accepted strings in the token graph created by the analyzer on the provided
    /// text, and then asserts that it's equal to the expected strings. Uses {@link
    /// TokenStreamToAutomaton} to create an automaton. Asserts the finite strings of the automaton are
    /// all and only the given valid strings.
    /// </summary>
    /// <param name = "analyzer">analyzer containing the SynonymFilter under test.</param>
    /// <param name = "text">text to be analyzed.</param>
    /// <param name = "expectedStrings">all expected finite strings.</param>
    public static void AssertGraphStrings(Analyzer analyzer, string text, params string[] expectedStrings)
    {
        CheckAnalysisConsistency(Random(), analyzer, true, text, true);
        using (TokenStream tokenStream = analyzer.TokenStream("dummy", text))
        {
            AssertGraphStrings(tokenStream, expectedStrings);
        }
    }

    /// <summary>
    /// Enumerates all accepted strings in the token graph created by the already initialized {@link
    /// TokenStream}.
    /// </summary>
    public static void AssertGraphStrings(TokenStream tokenStream, params string[] expectedStrings)
    {
        Lucene.Util.Automaton.Automaton automaton = new TokenStreamToAutomaton().ToAutomaton(tokenStream);
        HashSet<IntsRef> actualStringPaths = AutomatonTestUtil.GetFiniteStringsRecursive(automaton, -1);
        HashSet<string> expectedStringsSet = new HashSet<string>(DummyArrays.AsList(expectedStrings));
        BytesRefBuilder scratchBytesRefBuilder = new BytesRefBuilder();
        HashSet<string> actualStrings = new HashSet<string>();
        foreach (IntsRef ir in actualStringPaths)
        {
            actualStrings.Add(Lucene.Util.Fst.Util.ToBytesRef(ir, scratchBytesRefBuilder).Utf8ToString().Replace((char)(TokenStreamToAutomaton.POS_SEP), ' '));
        }

        foreach (string s in actualStrings)
        {
            AssertTrue("Analyzer created unexpected string path: " + s + "\nexpected:\n" + ToString(expectedStringsSet) + "\nactual:\n" + ToString(actualStrings), expectedStringsSet.Contains(s));
        }

        foreach (string s in expectedStrings)
        {
            AssertTrue("Analyzer created unexpected string path: " + s + "\nexpected:\n" + ToString(expectedStringsSet) + "\nactual:\n" + ToString(actualStrings), actualStrings.Contains(s));
        }
    }

    /// <summary>
    /// Returns all paths accepted by the token stream graph produced by analyzing text with the
    /// provided analyzer. The tokens {@link CharTermAttribute} values are concatenated, and separated
    /// with space.
    /// </summary>
    public static HashSet<string> GetGraphStrings(Analyzer analyzer, string text)
    {
        using (TokenStream tokenStream = analyzer.TokenStream("dummy", text))
        {
            return GetGraphStrings(tokenStream);
        }
    }

    /// <summary>
    /// Returns all paths accepted by the token stream graph produced by the already initialized {@link
    /// TokenStream}.
    /// </summary>
    public static HashSet<string> GetGraphStrings(TokenStream tokenStream)
    {
        Lucene.Util.Automaton.Automaton automaton = new TokenStreamToAutomaton().ToAutomaton(tokenStream);
        HashSet<IntsRef> actualStringPaths = AutomatonTestUtil.GetFiniteStringsRecursive(automaton, -1);
        BytesRefBuilder scratchBytesRefBuilder = new BytesRefBuilder();
        HashSet<string> paths = new HashSet<string>();
        foreach (IntsRef ir in actualStringPaths)
        {
            paths.Add(Lucene.Util.Fst.Util.ToBytesRef(ir, scratchBytesRefBuilder).Utf8ToString().Replace((char)(TokenStreamToAutomaton.POS_SEP), ' '));
        }

        return paths;
    }

    /// <summary>
    /// Returns a {@code String} summary of the tokens this analyzer produces on this text
    /// </summary>
    public static string ToString(Analyzer analyzer, string text)
    {
        using (TokenStream ts = analyzer.TokenStream("field", text))
        {
            StringBuilder b = new StringBuilder();
            CharTermAttribute termAtt = ts.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            PositionIncrementAttribute posIncAtt = ts.GetAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
            PositionLengthAttribute posLengthAtt = ts.GetAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
            OffsetAttribute offsetAtt = ts.GetAttribute<OffsetAttribute>(typeof(OffsetAttribute));
            AssertNotNull(offsetAtt);
            ts.Reset();
            int pos = -1;
            while (ts.IncrementToken())
            {
                pos += posIncAtt.GetPositionIncrement();
                b.Append(termAtt);
                b.Append(" at pos=");
                b.Append(pos);
                if (posLengthAtt != null)
                {
                    b.Append(" to pos=");
                    b.Append(pos + posLengthAtt.GetPositionLength());
                }

                b.Append(" offsets=");
                b.Append(offsetAtt.StartOffset());
                b.Append('-');
                b.Append(offsetAtt.EndOffset());
                b.Append('\n');
            }

            ts.End();
            return b.ToString();
        }
    }
}