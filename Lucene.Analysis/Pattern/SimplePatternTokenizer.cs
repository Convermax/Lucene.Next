using Lucene.Analysis.TokenAttributes;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Analysis.Pattern;

/// <summary>
/// This tokenizer uses a Lucene <see cref="RegExp"/> or (expert usage) a pre-built <see cref="Automaton"/>, to
/// locate tokens. The regexp syntax is more limited than <see cref="PatternTokenizer"/>, but the
/// tokenization is quite a bit faster. The provided regex should match valid token characters (not
/// token separator characters, like <c>String.split</c>). The matching is greedy: the longest match
/// at a given start point will be the next token. Empty string tokens are never produced.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class SimplePatternTokenizer : Tokenizer
{
    private readonly ICharTermAttribute termAtt;
    private readonly IOffsetAttribute offsetAtt;
    private readonly CharacterRunAutomaton runDFA;
    private readonly NFARunAutomaton runNFA;
    private char[] pendingChars = new char[8];
    private int pendingLimit;
    private int pendingUpto;
    private int offset;
    private int tokenUpto;
    private readonly char[] buffer = new char[1024];
    private int bufferLimit;
    private int bufferNextRead;
    /// <summary>
    /// See <see cref="RegExp"/> for the accepted syntax.
    /// </summary>
    public SimplePatternTokenizer(string regexp) : this(DEFAULT_TOKEN_ATTRIBUTE_FACTORY, new RegExp(regexp).ToAutomaton())
    {
    }

    /// <summary>
    /// Runs a pre-built automaton.
    /// </summary>
    public SimplePatternTokenizer(Automaton automaton) : this(DEFAULT_TOKEN_ATTRIBUTE_FACTORY, automaton)
    {
    }

    /// <summary>
    /// Runs a pre-built automaton. A deterministic automaton is run as a DFA; otherwise it is
    /// determinized lazily, as needed, while matching. To force up-front DFA execution, pass the
    /// result of <see cref="Operations.Determinize"/>.
    /// </summary>
    public SimplePatternTokenizer(AttributeFactory factory, Automaton automaton) : base(factory)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        if (automaton.IsDeterministic())
        {
            runDFA = new CharacterRunAutomaton(automaton);
            runNFA = null;
        }
        else
        {
            runDFA = null;
            runNFA = new NFARunAutomaton(automaton);
        }
    }

    private int Step(int state, int ch)
    {
        return runDFA != null ? runDFA.Step(state, ch) : runNFA.Step(state, ch);
    }

    private bool IsAccept(int state)
    {
        return runDFA != null ? runDFA.IsAccept(state) : runNFA.IsAccept(state);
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

            int state = Step(0, ch);
            if (state != -1)
            {
                // a token just possibly started; keep scanning to see if the token is accepted:
                int lastAcceptLength = -1;
                do
                {
                    if (IsAccept(state))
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

                    state = Step(state, ch);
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
    /// Pushes back the last <c>count</c> characters in current token's buffer.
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
            if (Asserts.Enabled && !(pendingUpto >= 0))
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

            AppendToToken((char)result);
            offset++;
        }
        else if (bufferLimit == -1)
        {
            return -1;
        }
        else
        {
            if (Asserts.Enabled && !(bufferNextRead <= bufferLimit))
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
            AppendToToken((char)result);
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

        if (Char.IsHighSurrogate((char)ch))
        {
            return Character.ToCodePoint((char)ch, (char)NextCodeUnit());
        }
        else
        {
            return ch;
        }
    }
}
