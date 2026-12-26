using System.Text;
using Lucene.QueryParsers.CharStreams;

namespace Lucene.QueryParsers.Surround.Parser;

/// <summary>
/// Token Manager.
/// </summary>
public class QueryParserTokenManager : IQueryParserConstants
{
    // Debug output.
    // (debugStream omitted).
    // Set debug output.
    // (setDebugStream omitted).
    private int JjStopStringLiteralDfa_1(int pos, long active0)
    {
        switch (pos)
        {
            default:
                return -1;
        }
    }

    private int JjStartNfa_1(int pos, long active0)
    {
        return JjMoveNfa_1(JjStopStringLiteralDfa_1(pos, active0), pos + 1);
    }

    private int JjStopAtPos(int pos, int kind)
    {
        jjmatchedKind = kind;
        jjmatchedPos = pos;
        return pos + 1;
    }

    private int JjMoveStringLiteralDfa0_1()
    {
        switch (curChar)
        {
            case 40:
                return JjStopAtPos(0, 13);
            case 41:
                return JjStopAtPos(0, 14);
            case 44:
                return JjStopAtPos(0, 15);
            case 58:
                return JjStopAtPos(0, 16);
            case 94:
                return JjStopAtPos(0, 17);
            default:
                return JjMoveNfa_1(0, 0);
        }
    }

    internal static readonly long[] jjbitVec0 = new long[]
    {
        unchecked((long)0xfffffffffffffffeL),
        unchecked((long)0xffffffffffffffffL),
        unchecked((long)0xffffffffffffffffL),
        unchecked((long)0xffffffffffffffffL)
    };
    internal static readonly long[] jjbitVec2 = new long[]
    {
        0x0L,
        0x0L,
        unchecked((long)0xffffffffffffffffL),
        unchecked((long)0xffffffffffffffffL)
    };
    private int JjMoveNfa_1(int startState, int curPos)
    {
        int startsAt = 0;
        jjnewStateCnt = 38;
        int i = 1;
        jjstateSet[0] = startState;
        int kind = 0x7fffffff;
        for (; ; )
        {
            if (++jjround == 0x7fffffff)
                ReInitRounds();
            if (curChar < 64)
            {
                long l = 1L << curChar;
                do
                {
                    switch (jjstateSet[--i])
                    {
                        case 0:
                            if ((0x7bffe8faffffd9ffL & l) != 0L)
                            {
                                if (kind > 22)
                                    kind = 22;
                                {
                                    JjCheckNAddStates(0, 4);
                                }
                            }
                            else if ((0x100002600L & l) != 0L)
                            {
                                if (kind > 7)
                                    kind = 7;
                            }
                            else if (curChar == 34)
                            {
                                JjCheckNAddStates(5, 7);
                            }

                            if ((0x3fc000000000000L & l) != 0L)
                            {
                                JjCheckNAddStates(8, 11);
                            }
                            else if (curChar == 49)
                            {
                                JjCheckNAddTwoStates(20, 21);
                            }

                            break;
                        case 19:
                            if ((0x3fc000000000000L & l) != 0L)
                            {
                                JjCheckNAddStates(8, 11);
                            }

                            break;
                        case 20:
                            if ((0x3ff000000000000L & l) != 0L)
                            {
                                JjCheckNAdd(17);
                            }

                            break;
                        case 21:
                            if ((0x3ff000000000000L & l) != 0L)
                            {
                                JjCheckNAdd(18);
                            }

                            break;
                        case 22:
                            if (curChar == 49)
                            {
                                JjCheckNAddTwoStates(20, 21);
                            }

                            break;
                        case 23:
                            if (curChar == 34)
                            {
                                JjCheckNAddStates(5, 7);
                            }

                            break;
                        case 24:
                            if ((unchecked((long)0xfffffffbffffffffL) & l) != 0L)
                            {
                                JjCheckNAddTwoStates(24, 25);
                            }

                            break;
                        case 25:
                            if (curChar == 34)
                                jjstateSet[jjnewStateCnt++] = 26;
                            break;
                        case 26:
                            if (curChar == 42 && kind > 18)
                                kind = 18;
                            break;
                        case 27:
                            if ((unchecked((long)0xfffffffbffffffffL) & l) != 0L)
                            {
                                JjCheckNAddStates(12, 14);
                            }

                            break;
                        case 29:
                            if (curChar == 34)
                            {
                                JjCheckNAddStates(12, 14);
                            }

                            break;
                        case 30:
                            if (curChar == 34 && kind > 19)
                                kind = 19;
                            break;
                        case 31:
                            if ((0x7bffe8faffffd9ffL & l) == 0L)
                                break;
                            if (kind > 22)
                                kind = 22;
                            {
                                JjCheckNAddStates(0, 4);
                            }

                            break;
                        case 32:
                            if ((0x7bffe8faffffd9ffL & l) != 0L)
                            {
                                JjCheckNAddTwoStates(32, 33);
                            }

                            break;
                        case 33:
                            if (curChar == 42 && kind > 20)
                                kind = 20;
                            break;
                        case 34:
                            if ((0x7bffe8faffffd9ffL & l) != 0L)
                            {
                                JjCheckNAddTwoStates(34, 35);
                            }

                            break;
                        case 35:
                            if ((unchecked((long)0x8000040000000000L) & l) == 0L)
                                break;
                            if (kind > 21)
                                kind = 21;
                            {
                                JjCheckNAddTwoStates(35, 36);
                            }

                            break;
                        case 36:
                            if ((unchecked((long)0xfbffecfaffffd9ffL) & l) == 0L)
                                break;
                            if (kind > 21)
                                kind = 21;
                            {
                                JjCheckNAdd(36);
                            }

                            break;
                        case 37:
                            if ((0x7bffe8faffffd9ffL & l) == 0L)
                                break;
                            if (kind > 22)
                                kind = 22;
                            {
                                JjCheckNAdd(37);
                            }

                            break;
                        default:
                            break;
                    }
                }
                while (i != startsAt);
            }
            else if (curChar < 128)
            {
                long l = 1L << (curChar & 63);
                do
                {
                    switch (jjstateSet[--i])
                    {
                        case 0:
                            if ((unchecked((long)0xffffffffbfffffffL) & l) != 0L)
                            {
                                if (kind > 22)
                                    kind = 22;
                                {
                                    JjCheckNAddStates(0, 4);
                                }
                            }

                            if ((0x400000004000L & l) != 0L)
                            {
                                if (kind > 12)
                                    kind = 12;
                            }
                            else if ((0x80000000800000L & l) != 0L)
                            {
                                if (kind > 11)
                                    kind = 11;
                            }
                            else if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 9;
                            else if (curChar == 65)
                                jjstateSet[jjnewStateCnt++] = 6;
                            else if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 3;
                            else if (curChar == 79)
                                jjstateSet[jjnewStateCnt++] = 1;
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 15;
                            else if (curChar == 78)
                                jjstateSet[jjnewStateCnt++] = 12;
                            break;
                        case 1:
                            if (curChar == 82 && kind > 8)
                                kind = 8;
                            break;
                        case 2:
                            if (curChar == 79)
                                jjstateSet[jjnewStateCnt++] = 1;
                            break;
                        case 3:
                            if (curChar == 114 && kind > 8)
                                kind = 8;
                            break;
                        case 4:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 3;
                            break;
                        case 5:
                            if (curChar == 68 && kind > 9)
                                kind = 9;
                            break;
                        case 6:
                            if (curChar == 78)
                                jjstateSet[jjnewStateCnt++] = 5;
                            break;
                        case 7:
                            if (curChar == 65)
                                jjstateSet[jjnewStateCnt++] = 6;
                            break;
                        case 8:
                            if (curChar == 100 && kind > 9)
                                kind = 9;
                            break;
                        case 9:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 8;
                            break;
                        case 10:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 9;
                            break;
                        case 11:
                            if (curChar == 84 && kind > 10)
                                kind = 10;
                            break;
                        case 12:
                            if (curChar == 79)
                                jjstateSet[jjnewStateCnt++] = 11;
                            break;
                        case 13:
                            if (curChar == 78)
                                jjstateSet[jjnewStateCnt++] = 12;
                            break;
                        case 14:
                            if (curChar == 116 && kind > 10)
                                kind = 10;
                            break;
                        case 15:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 14;
                            break;
                        case 16:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 15;
                            break;
                        case 17:
                            if ((0x80000000800000L & l) != 0L && kind > 11)
                                kind = 11;
                            break;
                        case 18:
                            if ((0x400000004000L & l) != 0L && kind > 12)
                                kind = 12;
                            break;
                        case 24:
                            {
                                JjAddStates(15, 16);
                            }

                            break;
                        case 27:
                            if ((unchecked((long)0xffffffffefffffffL) & l) != 0L)
                            {
                                JjCheckNAddStates(12, 14);
                            }

                            break;
                        case 28:
                            if (curChar == 92)
                                jjstateSet[jjnewStateCnt++] = 29;
                            break;
                        case 29:
                            if (curChar == 92)
                            {
                                JjCheckNAddStates(12, 14);
                            }

                            break;
                        case 31:
                            if ((unchecked((long)0xffffffffbfffffffL) & l) == 0L)
                                break;
                            if (kind > 22)
                                kind = 22;
                            {
                                JjCheckNAddStates(0, 4);
                            }

                            break;
                        case 32:
                            if ((unchecked((long)0xffffffffbfffffffL) & l) != 0L)
                            {
                                JjCheckNAddTwoStates(32, 33);
                            }

                            break;
                        case 34:
                            if ((unchecked((long)0xffffffffbfffffffL) & l) != 0L)
                            {
                                JjCheckNAddTwoStates(34, 35);
                            }

                            break;
                        case 36:
                            if ((unchecked((long)0xffffffffbfffffffL) & l) == 0L)
                                break;
                            if (kind > 21)
                                kind = 21;
                            jjstateSet[jjnewStateCnt++] = 36;
                            break;
                        case 37:
                            if ((unchecked((long)0xffffffffbfffffffL) & l) == 0L)
                                break;
                            if (kind > 22)
                                kind = 22;
                            {
                                JjCheckNAdd(37);
                            }

                            break;
                        default:
                            break;
                    }
                }
                while (i != startsAt);
            }
            else
            {
                int hiByte = (curChar >> 8);
                int i1 = hiByte >> 6;
                long l1 = 1L << (hiByte & 63);
                int i2 = (curChar & 0xff) >> 6;
                long l2 = 1L << (curChar & 63);
                do
                {
                    switch (jjstateSet[--i])
                    {
                        case 0:
                            if (!JjCanMove_0(hiByte, i1, i2, l1, l2))
                                break;
                            if (kind > 22)
                                kind = 22;
                            {
                                JjCheckNAddStates(0, 4);
                            }

                            break;
                        case 24:
                            if (JjCanMove_0(hiByte, i1, i2, l1, l2))
                            {
                                JjAddStates(15, 16);
                            }

                            break;
                        case 27:
                            if (JjCanMove_0(hiByte, i1, i2, l1, l2))
                            {
                                JjAddStates(12, 14);
                            }

                            break;
                        case 32:
                            if (JjCanMove_0(hiByte, i1, i2, l1, l2))
                            {
                                JjCheckNAddTwoStates(32, 33);
                            }

                            break;
                        case 34:
                            if (JjCanMove_0(hiByte, i1, i2, l1, l2))
                            {
                                JjCheckNAddTwoStates(34, 35);
                            }

                            break;
                        case 36:
                            if (!JjCanMove_0(hiByte, i1, i2, l1, l2))
                                break;
                            if (kind > 21)
                                kind = 21;
                            jjstateSet[jjnewStateCnt++] = 36;
                            break;
                        case 37:
                            if (!JjCanMove_0(hiByte, i1, i2, l1, l2))
                                break;
                            if (kind > 22)
                                kind = 22;
                            {
                                JjCheckNAdd(37);
                            }

                            break;
                        default:
                            if (i1 == 0 || l1 == 0 || i2 == 0 || l2 == 0)
                                break;
                            else
                                break;
                    }
                }
                while (i != startsAt);
            }

            if (kind != 0x7fffffff)
            {
                jjmatchedKind = kind;
                jjmatchedPos = curPos;
                kind = 0x7fffffff;
            }

            ++curPos;
            if ((i = jjnewStateCnt) == (startsAt = 38 - (jjnewStateCnt = startsAt)))
                return curPos;
            if (ReadChar() == false)
            {
                return curPos;
            }
        }
    }

    private int JjMoveStringLiteralDfa0_0()
    {
        return JjMoveNfa_0(0, 0);
    }

    private int JjMoveNfa_0(int startState, int curPos)
    {
        int startsAt = 0;
        jjnewStateCnt = 3;
        int i = 1;
        jjstateSet[0] = startState;
        int kind = 0x7fffffff;
        for (; ; )
        {
            if (++jjround == 0x7fffffff)
                ReInitRounds();
            if (curChar < 64)
            {
                long l = 1L << curChar;
                do
                {
                    switch (jjstateSet[--i])
                    {
                        case 0:
                            if ((0x3ff000000000000L & l) == 0L)
                                break;
                            if (kind > 23)
                                kind = 23;
                            {
                                JjAddStates(17, 18);
                            }

                            break;
                        case 1:
                            if (curChar == 46)
                            {
                                JjCheckNAdd(2);
                            }

                            break;
                        case 2:
                            if ((0x3ff000000000000L & l) == 0L)
                                break;
                            if (kind > 23)
                                kind = 23;
                            {
                                JjCheckNAdd(2);
                            }

                            break;
                        default:
                            break;
                    }
                }
                while (i != startsAt);
            }
            else if (curChar < 128)
            {
                long l = 1L << (curChar & 63);
                do
                {
                    switch (jjstateSet[--i])
                    {
                        default:
                            break;
                    }
                }
                while (i != startsAt);
            }
            else
            {
                int hiByte = (curChar >> 8);
                int i1 = hiByte >> 6;
                long l1 = 1L << (hiByte & 63);
                int i2 = (curChar & 0xff) >> 6;
                long l2 = 1L << (curChar & 63);
                do
                {
                    switch (jjstateSet[--i])
                    {
                        default:
                            if (i1 == 0 || l1 == 0 || i2 == 0 || l2 == 0)
                                break;
                            else
                                break;
                    }
                }
                while (i != startsAt);
            }

            if (kind != 0x7fffffff)
            {
                jjmatchedKind = kind;
                jjmatchedPos = curPos;
                kind = 0x7fffffff;
            }

            ++curPos;
            if ((i = jjnewStateCnt) == (startsAt = 3 - (jjnewStateCnt = startsAt)))
                return curPos;
            if (ReadChar() == false)
            {
                return curPos;
            }
        }
    }

    /// <summary>
    /// Token literal values.
    /// </summary>
    public static readonly string[] JjstrLiteralImages = new[]
    {
        "",
        null,
        null,
        null,
        null,
        null,
        null,
        null,
        null,
        null,
        null,
        null,
        null,
        "(",
        ")",
        ",",
        ":",
        "^",
        null,
        null,
        null,
        null,
        null,
        null
    };
    protected virtual Token JjFillToken()
    {
        Token t;
        string curTokenImage;
        int beginLine;
        int endLine;
        int beginColumn;
        int endColumn;
        string im = JjstrLiteralImages[jjmatchedKind];
        curTokenImage = (im == null) ? input_stream.Image : im;
        beginLine = input_stream.BeginLine;
        beginColumn = input_stream.BeginColumn;
        endLine = input_stream.EndLine;
        endColumn = input_stream.EndColumn;
        t = Token.NewToken(jjmatchedKind, curTokenImage);
        t.BeginLine = beginLine;
        t.EndLine = endLine;
        t.BeginColumn = beginColumn;
        t.EndColumn = endColumn;
        return t;
    }

    internal static readonly int[] jjnextStates = new[]
    {
        32,
        33,
        34,
        35,
        37,
        24,
        27,
        28,
        20,
        17,
        21,
        18,
        27,
        28,
        30,
        24,
        25,
        0,
        1
    };
    private static bool JjCanMove_0(int hiByte, int i1, int i2, long l1, long l2)
    {
        switch (hiByte)
        {
            case 0:
                return ((jjbitVec2[i2] & l2) != 0L);
            default:
                if ((jjbitVec0[i1] & l1) != 0L)
                    return true;
                return false;
        }
    }

    internal int curLexState = 1;
    internal int defaultLexState = 1;
    internal int jjnewStateCnt;
    internal int jjround;
    internal int jjmatchedPos;
    internal int jjmatchedKind;
    /// <summary>
    /// Get the next Token.
    /// </summary>
    public virtual Token GetNextToken()
    {
        Token matchedToken;
        int curPos = 0;
        for (; ; )
        {
            if (BeginToken() == false)
            {
                jjmatchedKind = 0;
                jjmatchedPos = -1;
                matchedToken = JjFillToken();
                return matchedToken;
            }

            switch (curLexState)
            {
                case 0:
                    jjmatchedKind = 0x7fffffff;
                    jjmatchedPos = 0;
                    curPos = JjMoveStringLiteralDfa0_0();
                    break;
                case 1:
                    jjmatchedKind = 0x7fffffff;
                    jjmatchedPos = 0;
                    curPos = JjMoveStringLiteralDfa0_1();
                    break;
            }

            if (jjmatchedKind != 0x7fffffff)
            {
                if (jjmatchedPos + 1 < curPos)
                    input_stream.Backup(curPos - jjmatchedPos - 1);
                if ((jjtoToken[jjmatchedKind >> 6] & (1L << (jjmatchedKind & 63))) != 0L)
                {
                    matchedToken = JjFillToken();
                    if (JjnewLexState[jjmatchedKind] != -1)
                        curLexState = JjnewLexState[jjmatchedKind];
                    return matchedToken;
                }
                else
                {
                    if (JjnewLexState[jjmatchedKind] != -1)
                        curLexState = JjnewLexState[jjmatchedKind];
                    continue;
                }
            }

            int error_line = input_stream.EndLine;
            int error_column = input_stream.EndColumn;
            string error_after = null;
            bool EOFSeen = false;
            try
            {
                input_stream.ReadChar();
                input_stream.Backup(1);
            }
            catch (IOException)
            {
                EOFSeen = true;
                error_after = curPos <= 1 ? "" : input_stream.Image;
                if (curChar == '\n' || curChar == '\r')
                {
                    error_line++;
                    error_column = 0;
                }
                else
                    error_column++;
            }

            if (!EOFSeen)
            {
                input_stream.Backup(1);
                error_after = curPos <= 1 ? "" : input_stream.Image;
            }

            throw new TokenMgrError(EOFSeen, curLexState, error_line, error_column, error_after, curChar, TokenMgrError.LexicalError);
        }
    }

    internal virtual void SkipLexicalActions(Token matchedToken)
    {
        switch (jjmatchedKind)
        {
            default:
                break;
        }
    }

    internal virtual void MoreLexicalActions()
    {
        jjimageLen += lengthOfMatch = jjmatchedPos + 1;
        switch (jjmatchedKind)
        {
            default:
                break;
        }
    }

    internal virtual void TokenLexicalActions(Token matchedToken)
    {
        switch (jjmatchedKind)
        {
            default:
                break;
        }
    }

    private void JjCheckNAdd(int state)
    {
        if (jjrounds[state] != jjround)
        {
            jjstateSet[jjnewStateCnt++] = state;
            jjrounds[state] = jjround;
        }
    }

    private void JjAddStates(int start, int end)
    {
        do
        {
            jjstateSet[jjnewStateCnt++] = jjnextStates[start];
        }
        while (start++ != end);
    }

    private void JjCheckNAddTwoStates(int state1, int state2)
    {
        JjCheckNAdd(state1);
        JjCheckNAdd(state2);
    }

    private void JjCheckNAddStates(int start, int end)
    {
        do
        {
            JjCheckNAdd(jjnextStates[start]);
        }
        while (start++ != end);
    }

    /// <summary>
    /// Constructor.
    /// </summary>
    public QueryParserTokenManager(ICharStream stream)
    {
        input_stream = stream;
        Init();
    }

    /// <summary>
    /// Constructor.
    /// </summary>
    public QueryParserTokenManager(ICharStream stream, int lexState)
    {
        Init();
        ReInit(stream);
        SwitchTo(lexState);
    }

    /// <summary>
    /// Reinitialise parser.
    /// </summary>
    public virtual void ReInit(ICharStream stream)
    {
        jjmatchedPos = jjnewStateCnt = 0;
        curLexState = defaultLexState;
        input_stream = stream;
        ReInitRounds();
    }

    private void ReInitRounds()
    {
        int i;
        jjround = unchecked((int)0x80000001);
        for (i = 38; i-- > 0;)
            jjrounds[i] = unchecked((int)0x80000000);
    }

    /// <summary>
    /// Reinitialise parser.
    /// </summary>
    public virtual void ReInit(ICharStream stream, int lexState)
    {
        ReInit(stream);
        SwitchTo(lexState);
    }

    /// <summary>
    /// Switch to specified lex state.
    /// </summary>
    public virtual void SwitchTo(int lexState)
    {
        if (lexState >= 2 || lexState < 0)
            throw new TokenMgrError("Error: Ignoring invalid lexical state : " + lexState + ". State unchanged.", TokenMgrError.InvalidLexicalState);
        else
            curLexState = lexState;
    }

    /// <summary>
    /// Lexer state names.
    /// </summary>
    public static readonly string[] LexStateNames = new[]
    {
        "Boost",
        "DEFAULT"
    };
    /// <summary>
    /// Lex State array.
    /// </summary>
    public static readonly int[] JjnewLexState = new[]
    {
        -1,
        -1,
        -1,
        -1,
        -1,
        -1,
        -1,
        -1,
        -1,
        -1,
        -1,
        -1,
        -1,
        -1,
        -1,
        -1,
        -1,
        0,
        -1,
        -1,
        -1,
        -1,
        -1,
        1
    };
    internal static readonly long[] jjtoToken = new[]
    {
        0xffff01L
    };
    internal static readonly long[] jjtoSkip = new[]
    {
        0x80L
    };
    internal static readonly long[] jjtoSpecial = new[]
    {
        0x0L
    };
    internal static readonly long[] jjtoMore = new[]
    {
        0x0L
    };
    protected ICharStream input_stream;
    private readonly int[] jjrounds = new int[38];
    private readonly int[] jjstateSet = new int[2 * 38];
    private readonly StringBuilder jjimage = new StringBuilder();
    private StringBuilder image;
    private int jjimageLen;
    private int lengthOfMatch;
    protected int curChar;

    // False at the end of the input, where Java has an exception
    private bool ReadChar()
    {
        try
        {
            if (input_stream.TryReadChar(out char next))
            {
                curChar = next;
                return true;
            }
        }
        catch (IOException)
        {
        }

        return false;
    }

    private bool BeginToken()
    {
        try
        {
            if (input_stream.TryBeginToken(out char next))
            {
                curChar = next;
                return true;
            }
        }
        catch (Exception)
        {
        }

        return false;
    }

    public void Init()
    {
        image = jjimage;
    }
}
