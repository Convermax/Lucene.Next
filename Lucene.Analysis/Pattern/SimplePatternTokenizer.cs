using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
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

namespace Lucene.Analysis.Pattern;
public sealed class SimplePatternTokenizer : Tokenizer
{
    private readonly CharTermAttribute termAtt ;
    private readonly OffsetAttribute offsetAtt;
    private readonly CharacterRunAutomaton runDFA;
    private char[] pendingChars = new char[8];
    private int pendingLimit;
    private int pendingUpto;
    private int offset;
    private int tokenUpto;
    private readonly char[] buffer = new char[1024];
    private int bufferLimit;
    private int bufferNextRead;
    /// <summary>
    /// See {@link RegExp} for the accepted syntax.
    /// </summary>
    public SimplePatternTokenizer(string regexp) : this(DEFAULT_TOKEN_ATTRIBUTE_FACTORY, regexp, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT)
    {
    }

    /// <summary>
    /// Runs a pre-built automaton.
    /// </summary>
    public SimplePatternTokenizer(Lucene.Util.Automaton.Automaton dfa) : this(DEFAULT_TOKEN_ATTRIBUTE_FACTORY, dfa)
    {
    }

    /// <summary>
    /// See {@link RegExp} for the accepted syntax.
    /// </summary>
    public SimplePatternTokenizer(AttributeFactory factory, string regexp, int determinizeWorkLimit) : this(factory, new RegExp(regexp).ToAutomaton())
    {
    }

    /// <summary>
    /// Runs a pre-built automaton.
    /// </summary>
    public SimplePatternTokenizer(AttributeFactory factory, Lucene.Util.Automaton.Automaton dfa) : base(factory)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        // we require user to do this up front because it is a possibly very costly operation, and user
        // may be creating us frequently, not
        // realizing this ctor is otherwise trappy
        if (dfa.IsDeterministic() == false)
        {
            throw new ArgumentException("please determinize the incoming automaton first");
        }

        runDFA = new CharacterRunAutomaton(dfa);
    }

    public override bool IncrementToken()
    {
        ClearAttributes();
        tokenUpto = 0;
        while (true)
        {
            int offsetStart = offset;
            int ch = NextCodePoint();
            if (ch == -1)
            {
                return false;
            }

            int state = runDFA.Step(0, ch);
            if (state != -1)
            {
                // a token just possibly started; keep scanning to see if the token is accepted:
                int lastAcceptLength = -1;
                do
                {
                    if (runDFA.IsAccept(state))
                    {
                        // record that the token matches here, but keep scanning in case a longer match also
                        // works (greedy):
                        lastAcceptLength = tokenUpto;
                    }

                    ch = NextCodePoint();
                    if (ch == -1)
                    {
                        break;
                    }

                    state = runDFA.Step(state, ch);
                }
                while (state != -1);
                if (lastAcceptLength != -1)
                {
                    // we found a token
                    int extra = tokenUpto - lastAcceptLength;
                    if (extra != 0)
                    {
                        PushBack(extra);
                    }

                    termAtt.SetLength(lastAcceptLength);
                    offsetAtt.SetOffset(CorrectOffset(offsetStart), CorrectOffset(offsetStart + lastAcceptLength));
                    return true;
                }
                else if (ch == -1)
                {
                    return false;
                }
                else
                {
                    // false alarm: there was no token here; push back all but the first character we scanned
                    PushBack(tokenUpto - 1);
                    tokenUpto = 0;
                }
            }
            else
            {
                tokenUpto = 0;
            }
        }
    }

    public override void End()
    {
        base.End();
        int ofs = CorrectOffset(offset + pendingLimit - pendingUpto);
        offsetAtt.SetOffset(ofs, ofs);
    }

    public override void Reset()
    {
        base.Reset();
        offset = 0;
        pendingUpto = 0;
        pendingLimit = 0;
        tokenUpto = 0;
        bufferNextRead = 0;
        bufferLimit = 0;
    }

    /// <summary>
    /// Pushes back the last {@code count} characters in current token's buffer.
    /// </summary>
    private void PushBack(int count)
    {
        if (pendingLimit == 0)
        {
            if (bufferLimit != -1 && bufferNextRead >= count)
            {
                // optimize common case when the chars we are pushing back are still in the buffer
                bufferNextRead -= count;
            }
            else
            {
                if (count > pendingChars.Length)
                {
                    pendingChars = ArrayUtil.Grow(pendingChars, count);
                }

                Array.Copy(termAtt.Buffer, tokenUpto - count, pendingChars, 0, count);
                pendingLimit = count;
            }
        }
        else
        {
            // we are pushing back what is already in our pending buffer
            pendingUpto -= count;
            if (!(pendingUpto >= 0))
                throw new InvalidOperationException("pendingUpto>=0");
        }

        offset -= count;
    }

    private void AppendToToken(char ch)
    {
        char[] buffer = termAtt.Buffer;
        if (tokenUpto == buffer.Length)
        {
            buffer = termAtt.ResizeBuffer(tokenUpto + 1);
        }

        buffer[tokenUpto++] = ch;
    }

    private int NextCodeUnit()
    {
        int result;
        if (pendingUpto < pendingLimit)
        {
            result = pendingChars[pendingUpto++];
            if (pendingUpto == pendingLimit)
            {
                // We used up the pending buffer
                pendingUpto = 0;
                pendingLimit = 0;
            }

            AppendToToken((char)(result));
            offset++;
        }
        else if (bufferLimit == -1)
        {
            return -1;
        }
        else
        {
            if (!(bufferNextRead <= bufferLimit))
                throw new InvalidOperationException("bufferNextRead=" + bufferNextRead + " bufferLimit=" + bufferLimit);
            if (bufferNextRead == bufferLimit)
            {
                bufferLimit = input.Read(buffer, 0, buffer.Length);
                if (bufferLimit <= 0)
                {
                    bufferLimit = -1;
                    return -1;
                }

                bufferNextRead = 0;
            }

            result = buffer[bufferNextRead++];
            offset++;
            AppendToToken((char)(result));
        }

        return result;
    }

    private int NextCodePoint()
    {
        int ch = NextCodeUnit();
        if (ch == -1)
        {
            return ch;
        }

        if (Char.IsHighSurrogate((char)(ch)))
        {
            return Character.ToCodePoint((char)(ch), (char)(NextCodeUnit()));
        }
        else
        {
            return ch;
        }
    }
}