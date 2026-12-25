using Lucene.Analysis.TokenAttributes;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Analysis.Pattern;

/// <summary>
/// This tokenizer uses a Lucene <see cref="RegExp"/> or (expert usage) a pre-built <see cref="Automaton"/>, to
/// locate tokens. The regexp syntax is more limited than <see cref="PatternTokenizer"/>, but the
/// tokenization is quite a bit faster. This is just like <see cref="SimplePatternTokenizer"/> except that
/// the pattern should make valid token separator characters, like <c>String.split</c>. Empty string
/// tokens are never produced.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class SimplePatternSplitTokenizer : Tokenizer
{
    private readonly ICharTermAttribute termAtt;
    private readonly IOffsetAttribute offsetAtt;
    private readonly CharacterRunAutomaton runDFA;
    private readonly NFARunAutomaton runNFA;
    private char[] pendingChars = new char[8];
    private int tokenUpto;
    private int pendingLimit;
    private int pendingUpto;
    private int offset;
    private int sepUpto;
    private readonly char[] buffer = new char[1024];
    private int bufferLimit;
    private int bufferNextRead;
    /// <summary>
    /// See <see cref="RegExp"/> for the accepted syntax.
    /// </summary>
    public SimplePatternSplitTokenizer(string regexp) : this(DEFAULT_TOKEN_ATTRIBUTE_FACTORY, new RegExp(regexp).ToAutomaton())
    {
    }

    /// <summary>
    /// Runs a pre-built automaton.
    /// </summary>
    public SimplePatternSplitTokenizer(Automaton automaton) : this(DEFAULT_TOKEN_ATTRIBUTE_FACTORY, automaton)
    {
    }

    /// <summary>
    /// Runs a pre-built automaton. A deterministic automaton is run as a DFA; otherwise it is
    /// determinized lazily, as needed, while matching. To force up-front DFA execution, pass the
    /// result of <see cref="Operations.Determinize"/>.
    /// </summary>
    public SimplePatternSplitTokenizer(AttributeFactory factory, Automaton automaton) : base(factory)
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

    private void FillToken(int offsetStart)
    {
        termAtt.SetLength(tokenUpto);
        offsetAtt.SetOffset(CorrectOffset(offsetStart), CorrectOffset(offsetStart + tokenUpto));
    }

    public override bool IncrementToken()
    {
        int offsetStart = offset;
        ClearAttributes();
        tokenUpto = 0;
        while (true)
        {
            sepUpto = 0;
            // The automaton operates in Unicode space, not UTF16 (java's char):
            int ch = NextCodePoint();
            if (ch == -1)
            {
                if (tokenUpto > 0)
                {
                    FillToken(offsetStart);
                    return true;
                }
                else
                {
                    return false;
                }
            }

            int state = Step(0, ch);
            if (state != -1)
            {
                // a token separator just possibly started; keep scanning to see if the token is accepted:
                int lastAcceptLength = -1;
                do
                {
                    if (IsAccept(state))
                    {
                        // record that the token separator matches here, but keep scanning in case a longer
                        // match also works (greedy):
                        lastAcceptLength = sepUpto;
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
                    // we found a token separator; strip the trailing separator we just matched from the
                    // token:
                    int extra = sepUpto - lastAcceptLength;
                    if (extra != 0)
                    {
                        PushBack(extra);
                    }

                    tokenUpto -= lastAcceptLength;
                    if (tokenUpto > 0)
                    {
                        FillToken(offsetStart);
                        return true;
                    }
                    else
                    {
                        // we matched one token separator immediately after another
                        offsetStart = offset;
                    }
                }
                else if (ch == -1)
                {
                    if (tokenUpto > 0)
                    {
                        FillToken(offsetStart);
                        return true;
                    }
                    else
                    {
                        return false;
                    }
                }
                else
                {
                    // false alarm: there was no token separator here; push back all but the first character
                    // we scanned
                    PushBack(sepUpto - 1);
                }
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
        sepUpto = 0;
        bufferNextRead = 0;
        bufferLimit = 0;
    }

    /// <summary>
    /// Pushes back the last <c>count</c> characters in current token's buffer.
    /// </summary>
    private void PushBack(int count)
    {
        tokenUpto -= count;
        if (Asserts.Enabled && !(tokenUpto >= 0))
            throw new InvalidOperationException("tokenUpto>=0");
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

                Array.Copy(termAtt.Buffer, tokenUpto, pendingChars, 0, count);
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
        sepUpto++;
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

        if (char.IsHighSurrogate((char)ch))
        {
            return Character.ToCodePoint((char)ch, (char)NextCodeUnit());
        }
        else
        {
            return ch;
        }
    }
}
