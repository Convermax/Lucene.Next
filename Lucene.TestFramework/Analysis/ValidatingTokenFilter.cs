using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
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
public sealed class ValidatingTokenFilter : TokenFilter
{
    private static readonly int MAX_DEBUG_TOKENS = 20;
    private int pos;
    private int lastStartOffset;
    // Maps position to the start/end offset:
    private readonly Dictionary<int, int> posToStartOffset = new Dictionary<int, int>();
    private readonly Dictionary<int, int> posToEndOffset = new Dictionary<int, int>();
    private readonly PositionIncrementAttribute posIncAtt;
    private readonly PositionLengthAttribute posLenAtt;
    private readonly OffsetAttribute offsetAtt;
    private readonly CharTermAttribute termAtt;
    // record the last MAX_DEBUG_TOKENS tokens seen so they can be dumped on failure
    private readonly ArrayDeque<Token> tokens = new ArrayDeque<Token>();
    private readonly string name;
    /// <summary>
    /// The name arg is used to identify this stage when throwing exceptions (useful if you have more
    /// than one instance in your chain).
    /// </summary>
    public ValidatingTokenFilter(TokenStream @in, string name) : base(@in)
    {
        this.name = name;
        posIncAtt = GetAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        posLenAtt = GetAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
        offsetAtt = GetAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        termAtt = GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
        {
            return false;
        }

        int startOffset = 0;
        int endOffset = 0;
        int posLen = 0;
        int posInc = 0;
        if (posIncAtt != null)
        {
            posInc = posIncAtt.GetPositionIncrement();
        }

        if (offsetAtt != null)
        {
            startOffset = offsetAtt.StartOffset();
            endOffset = offsetAtt.EndOffset();
        }

        posLen = posLenAtt == null ? 1 : posLenAtt.GetPositionLength();
        AddToken(startOffset, endOffset, posInc);
        if (posIncAtt != null)
        {
            pos += posInc;
            if (pos == -1)
            {
                DumpValidatingTokenFilters(this, DummySystem.err);
                throw new InvalidOperationException(name + ": first posInc must be > 0");
            }
        }

        if (offsetAtt != null)
        {
            if (startOffset < lastStartOffset)
            {
                DumpValidatingTokenFilters(this, DummySystem.err);
                throw new InvalidOperationException(name + ": offsets must not go backwards startOffset=" + startOffset + " is < lastStartOffset=" + lastStartOffset);
            }

            lastStartOffset = offsetAtt.StartOffset();
        }

        if (offsetAtt != null && posIncAtt != null)
        {
            if (!posToStartOffset.ContainsKey(pos))
            {
                // First time we've seen a token leaving from this position:
                posToStartOffset.Put(pos, startOffset); // System.out.println(name + "  + s " + pos + " -> " + startOffset);
            }
            else
            {
                // We've seen a token leaving from this position
                // before; verify the startOffset is the same:
                // System.out.println(name + "  + vs " + pos + " -> " + startOffset);
                int oldStartOffset = posToStartOffset[pos];
                if (oldStartOffset != startOffset)
                {
                    DumpValidatingTokenFilters(this, DummySystem.err);
                    throw new InvalidOperationException(name + ": inconsistent startOffset at pos=" + pos + ": " + oldStartOffset + " vs " + startOffset + "; token=" + termAtt);
                }
            }

            int endPos = pos + posLen;
            if (!posToEndOffset.ContainsKey(endPos))
            {
                // First time we've seen a token arriving to this position:
                posToEndOffset.Put(endPos, endOffset); // System.out.println(name + "  + e " + endPos + " -> " + endOffset);
            }
            else
            {
                // We've seen a token arriving to this position
                // before; verify the endOffset is the same:
                // System.out.println(name + "  + ve " + endPos + " -> " + endOffset);
                int oldEndOffset = posToEndOffset[endPos];
                if (oldEndOffset != endOffset)
                {
                    DumpValidatingTokenFilters(this, DummySystem.err);
                    throw new InvalidOperationException(name + ": inconsistent endOffset at pos=" + endPos + ": " + oldEndOffset + " vs " + endOffset + "; token=" + termAtt);
                }
            }
        }

        return true;
    }

    public override void End()
    {
        base.End(); // TODO: what else to validate
    // TODO: check that endOffset is >= max(endOffset)
    // we've seen
    }

    public override void Reset()
    {
        base.Reset();
        pos = -1;
        posToStartOffset.Clear();
        posToEndOffset.Clear();
        lastStartOffset = 0;
        tokens.Clear();
    }

    private void AddToken(int startOffset, int endOffset, int posInc)
    {
        if (tokens.Count == MAX_DEBUG_TOKENS)
        {
            tokens.Remove();
        }

        tokens.AddLast(new Token(CharBuffer.Wrap( termAtt.ToString()), posInc, startOffset, endOffset));
    }

    /// <summary>
    /// Prints details about consumed tokens stored in any ValidatingTokenFilters in the input chain
    /// </summary>
    /// <param name = "in">the input token stream</param>
    /// <param name = "out">the output print stream</param>
    public static void DumpValidatingTokenFilters(TokenStream @in, TextWriter @out)
    {
        if (@in is TokenFilter)
        {
            DumpValidatingTokenFilters(((TokenFilter)(@in)).Unwrap(), @out);
            if (@in is ValidatingTokenFilter)
            {
                @out.Println(((ValidatingTokenFilter)(@in)).Dump());
            }
        }
    }

    public string Dump()
    {
        StringBuilder buf = new StringBuilder();
        buf.Append(name).Append(": ");
        foreach (Token token in tokens)
        {
            buf.Append(String.Format(Locale.ROOT, "{0}<[{1}-{2}] +{3}> ", token, token.StartOffset(), token.EndOffset(), token.GetPositionIncrement()));
        }

        return buf.ToString();
    }
}