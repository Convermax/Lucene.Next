using Lucene.Queryparser.Charstream;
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

namespace Lucene.Queryparser.Flexible.Standard.Parser;
public class StandardSyntaxParserTokenManager : StandardSyntaxParserConstants
{
    /// <summary>
    /// Debug output.
    /// </summary>
     // (debugStream omitted).
    /// <summary>
    /// Set debug output.
    /// </summary>
     // (setDebugStream omitted).
    private int JjStopStringLiteralDfa_2(int pos, long active0)
    {
        switch (pos)
        {
            case 0:
                if ((active0 & 0x800L) != 0L)
                {
                    jjmatchedKind = 25;
                    return 32;
                }

                return -1;
            case 1:
                if ((active0 & 0x800L) != 0L)
                {
                    jjmatchedKind = 25;
                    jjmatchedPos = 1;
                    return 32;
                }

                return -1;
            default:
                return -1;
                break;
        }
    }

    private int JjStartNfa_2(int pos, long active0)
    {
        return JjMoveNfa_2(JjStopStringLiteralDfa_2(pos, active0), pos + 1);
    }

    private int JjStopAtPos(int pos, int kind)
    {
        jjmatchedKind = kind;
        jjmatchedPos = pos;
        return pos + 1;
    }

    private int JjMoveStringLiteralDfa0_2()
    {
        switch (curChar)
        {
            case 40:
                return JjStopAtPos(0, 29);
            case 41:
                return JjStopAtPos(0, 14);
            case 43:
                return JjStopAtPos(0, 12);
            case 45:
                return JjStopAtPos(0, 13);
            case 58:
                return JjStopAtPos(0, 15);
            case 60:
                jjmatchedKind = 17;
                return JjMoveStringLiteralDfa1_2(0x40000L);
            case 61:
                return JjStopAtPos(0, 16);
            case 62:
                jjmatchedKind = 19;
                return JjMoveStringLiteralDfa1_2(0x100000L);
            case 64:
                return JjStopAtPos(0, 56);
            case 91:
                return JjStopAtPos(0, 27);
            case 94:
                return JjStopAtPos(0, 21);
            case 102:
                return JjMoveStringLiteralDfa1_2(0x800L);
            case 123:
                return JjStopAtPos(0, 28);
            case 126:
                return JjStopAtPos(0, 22);
            default:
                return JjMoveNfa_2(0, 0);
                break;
        }
    }

    private int JjMoveStringLiteralDfa1_2(long active0)
    {
        try
        {
            curChar = input_stream.ReadChar();
        }
        catch (java.io.IOException e)
        {
            JjStopStringLiteralDfa_2(0, active0);
            return 1;
        }

        switch (curChar)
        {
            case 61:
                if ((active0 & 0x40000L) != 0L)
                    return JjStopAtPos(1, 18);
                else if ((active0 & 0x100000L) != 0L)
                    return JjStopAtPos(1, 20);
                break;
            case 110:
                return JjMoveStringLiteralDfa2_2(active0, 0x800L);
            default:
                break;
        }

        return JjStartNfa_2(0, active0);
    }

    private int JjMoveStringLiteralDfa2_2(long old0, long active0)
    {
        if (((active0 &= old0)) == 0L)
            return JjStartNfa_2(0, old0);
        try
        {
            curChar = input_stream.ReadChar();
        }
        catch (java.io.IOException e)
        {
            JjStopStringLiteralDfa_2(1, active0);
            return 2;
        }

        switch (curChar)
        {
            case 58:
                if ((active0 & 0x800L) != 0L)
                    return JjStopAtPos(2, 11);
                break;
            default:
                break;
        }

        return JjStartNfa_2(1, active0);
    }

    internal static readonly long[] jjbitVec0 = new[]
    {
        0x1L,
        0x0L,
        0x0L,
        0x0L
    };
    internal static readonly long[] jjbitVec1 = new[]
    {
        0xfffffffffffffffeL,
        0xffffffffffffffffL,
        0xffffffffffffffffL,
        0xffffffffffffffffL
    };
    internal static readonly long[] jjbitVec3 = new[]
    {
        0x0L,
        0x0L,
        0xffffffffffffffffL,
        0xffffffffffffffffL
    };
    internal static readonly long[] jjbitVec4 = new[]
    {
        0xfffefffffffffffeL,
        0xffffffffffffffffL,
        0xffffffffffffffffL,
        0xffffffffffffffffL
    };
    private int JjMoveNfa_2(int startState, int curPos)
    {
        int startsAt = 0;
        jjnewStateCnt = 32;
        int i = 1;
        jjstateSet[0] = startState;
        int kind = 0x7fffffff;
        for (;;)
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
                        case 32:
                        case 23:
                            if ((0x8bff7cf8ffffd9ffL & l) == 0L)
                                break;
                            if (kind > 25)
                                kind = 25;
                        {
                            JjCheckNAddTwoStates(23, 24);
                        }

                            break;
                        case 0:
                            if ((0x8bff54f8ffffd9ffL & l) != 0L)
                            {
                                if (kind > 25)
                                    kind = 25;
                                {
                                    JjCheckNAddTwoStates(23, 24);
                                }
                            }
                            else if ((0x100002600L & l) != 0L)
                            {
                                if (kind > 7)
                                    kind = 7;
                            }
                            else if (curChar == 47)
                            {
                                JjCheckNAddStates(0, 2);
                            }
                            else if (curChar == 34)
                            {
                                JjCheckNAddStates(3, 5);
                            }
                            else if (curChar == 33)
                            {
                                if (kind > 10)
                                    kind = 10;
                            }

                            if ((0x3ff000000000000L & l) != 0L)
                            {
                                if (kind > 24)
                                    kind = 24;
                                {
                                    JjCheckNAddTwoStates(19, 20);
                                }
                            }
                            else if (curChar == 38)
                                jjstateSet[jjnewStateCnt++] = 4;
                            break;
                        case 4:
                            if (curChar == 38 && kind > 8)
                                kind = 8;
                            break;
                        case 5:
                            if (curChar == 38)
                                jjstateSet[jjnewStateCnt++] = 4;
                            break;
                        case 13:
                            if (curChar == 33 && kind > 10)
                                kind = 10;
                            break;
                        case 14:
                            if (curChar == 34)
                            {
                                JjCheckNAddStates(3, 5);
                            }

                            break;
                        case 15:
                            if ((0xfffffffbffffffffL & l) != 0L)
                            {
                                JjCheckNAddStates(3, 5);
                            }

                            break;
                        case 17:
                        {
                            JjCheckNAddStates(3, 5);
                        }

                            break;
                        case 18:
                            if (curChar == 34 && kind > 23)
                                kind = 23;
                            break;
                        case 19:
                            if ((0x3ff000000000000L & l) == 0L)
                                break;
                            if (kind > 24)
                                kind = 24;
                        {
                            JjCheckNAddTwoStates(19, 20);
                        }

                            break;
                        case 20:
                            if (curChar == 46)
                            {
                                JjCheckNAdd(21);
                            }

                            break;
                        case 21:
                            if ((0x3ff000000000000L & l) == 0L)
                                break;
                            if (kind > 24)
                                kind = 24;
                        {
                            JjCheckNAdd(21);
                        }

                            break;
                        case 22:
                            if ((0x8bff54f8ffffd9ffL & l) == 0L)
                                break;
                            if (kind > 25)
                                kind = 25;
                        {
                            JjCheckNAddTwoStates(23, 24);
                        }

                            break;
                        case 25:
                            if (kind > 25)
                                kind = 25;
                        {
                            JjCheckNAddTwoStates(23, 24);
                        }

                            break;
                        case 27:
                        case 29:
                            if (curChar == 47)
                            {
                                JjCheckNAddStates(0, 2);
                            }

                            break;
                        case 28:
                            if ((0xffff7fffffffffffL & l) != 0L)
                            {
                                JjCheckNAddStates(0, 2);
                            }

                            break;
                        case 31:
                            if (curChar == 47 && kind > 26)
                                kind = 26;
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
                        case 32:
                            if ((0x97ffffff87fffffeL & l) != 0L)
                            {
                                if (kind > 25)
                                    kind = 25;
                                {
                                    JjCheckNAddTwoStates(23, 24);
                                }
                            }
                            else if (curChar == 92)
                            {
                                JjCheckNAddTwoStates(25, 25);
                            }

                            break;
                        case 0:
                            if ((0x97ffffff87fffffeL & l) != 0L)
                            {
                                if (kind > 25)
                                    kind = 25;
                                {
                                    JjCheckNAddTwoStates(23, 24);
                                }
                            }
                            else if (curChar == 92)
                            {
                                JjCheckNAdd(25);
                            }

                            if (curChar == 78)
                                jjstateSet[jjnewStateCnt++] = 11;
                            else if (curChar == 124)
                                jjstateSet[jjnewStateCnt++] = 8;
                            else if (curChar == 79)
                                jjstateSet[jjnewStateCnt++] = 6;
                            else if (curChar == 65)
                                jjstateSet[jjnewStateCnt++] = 2;
                            break;
                        case 1:
                            if (curChar == 68 && kind > 8)
                                kind = 8;
                            break;
                        case 2:
                            if (curChar == 78)
                                jjstateSet[jjnewStateCnt++] = 1;
                            break;
                        case 3:
                            if (curChar == 65)
                                jjstateSet[jjnewStateCnt++] = 2;
                            break;
                        case 6:
                            if (curChar == 82 && kind > 9)
                                kind = 9;
                            break;
                        case 7:
                            if (curChar == 79)
                                jjstateSet[jjnewStateCnt++] = 6;
                            break;
                        case 8:
                            if (curChar == 124 && kind > 9)
                                kind = 9;
                            break;
                        case 9:
                            if (curChar == 124)
                                jjstateSet[jjnewStateCnt++] = 8;
                            break;
                        case 10:
                            if (curChar == 84 && kind > 10)
                                kind = 10;
                            break;
                        case 11:
                            if (curChar == 79)
                                jjstateSet[jjnewStateCnt++] = 10;
                            break;
                        case 12:
                            if (curChar == 78)
                                jjstateSet[jjnewStateCnt++] = 11;
                            break;
                        case 15:
                            if ((0xffffffffefffffffL & l) != 0L)
                            {
                                JjCheckNAddStates(3, 5);
                            }

                            break;
                        case 16:
                            if (curChar == 92)
                                jjstateSet[jjnewStateCnt++] = 17;
                            break;
                        case 17:
                        {
                            JjCheckNAddStates(3, 5);
                        }

                            break;
                        case 22:
                            if ((0x97ffffff87fffffeL & l) == 0L)
                                break;
                            if (kind > 25)
                                kind = 25;
                        {
                            JjCheckNAddTwoStates(23, 24);
                        }

                            break;
                        case 23:
                            if ((0x97ffffff87fffffeL & l) == 0L)
                                break;
                            if (kind > 25)
                                kind = 25;
                        {
                            JjCheckNAddTwoStates(23, 24);
                        }

                            break;
                        case 24:
                            if (curChar == 92)
                            {
                                JjCheckNAddTwoStates(25, 25);
                            }

                            break;
                        case 25:
                            if (kind > 25)
                                kind = 25;
                        {
                            JjCheckNAddTwoStates(23, 24);
                        }

                            break;
                        case 26:
                            if (curChar == 92)
                            {
                                JjCheckNAdd(25);
                            }

                            break;
                        case 28:
                        {
                            JjAddStates(0, 2);
                        }

                            break;
                        case 30:
                            if (curChar == 92)
                                jjstateSet[jjnewStateCnt++] = 29;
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
                        case 32:
                        case 23:
                            if (!JjCanMove_2(hiByte, i1, i2, l1, l2))
                                break;
                            if (kind > 25)
                                kind = 25;
                        {
                            JjCheckNAddTwoStates(23, 24);
                        }

                            break;
                        case 0:
                            if (JjCanMove_0(hiByte, i1, i2, l1, l2))
                            {
                                if (kind > 7)
                                    kind = 7;
                            }

                            if (JjCanMove_2(hiByte, i1, i2, l1, l2))
                            {
                                if (kind > 25)
                                    kind = 25;
                                {
                                    JjCheckNAddTwoStates(23, 24);
                                }
                            }

                            break;
                        case 15:
                        case 17:
                            if (JjCanMove_1(hiByte, i1, i2, l1, l2))
                            {
                                JjCheckNAddStates(3, 5);
                            }

                            break;
                        case 22:
                            if (!JjCanMove_2(hiByte, i1, i2, l1, l2))
                                break;
                            if (kind > 25)
                                kind = 25;
                        {
                            JjCheckNAddTwoStates(23, 24);
                        }

                            break;
                        case 25:
                            if (!JjCanMove_1(hiByte, i1, i2, l1, l2))
                                break;
                            if (kind > 25)
                                kind = 25;
                        {
                            JjCheckNAddTwoStates(23, 24);
                        }

                            break;
                        case 28:
                            if (JjCanMove_1(hiByte, i1, i2, l1, l2))
                            {
                                JjAddStates(0, 2);
                            }

                            break;
                        default:
                            if (i1 == 0 || l1 == 0 || i2 == 0 || l2 == 0)
                                break;
                            else
                                break;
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
            if ((i = jjnewStateCnt) == (startsAt = 32 - (jjnewStateCnt = startsAt)))
                return curPos;
            try
            {
                curChar = input_stream.ReadChar();
            }
            catch (java.io.IOException e)
            {
                return curPos;
            }
        }
    }

    private int JjStopStringLiteralDfa_0(int pos, long active0)
    {
        switch (pos)
        {
            case 0:
                if ((active0 & 0x800000000000L) != 0L)
                    return 19;
                if ((active0 & 0x80000000L) != 0L)
                    return 79;
                if ((active0 & 0x400000000L) != 0L)
                    return 63;
                return -1;
            case 1:
                if ((active0 & 0x400000000L) != 0L)
                    return 62;
                if ((active0 & 0x800000000000L) != 0L)
                    return 18;
                return -1;
            case 2:
                if ((active0 & 0x800000000000L) != 0L)
                    return 17;
                if ((active0 & 0x400000000L) != 0L)
                    return 61;
                return -1;
            case 3:
                if ((active0 & 0x400000000L) != 0L)
                    return 60;
                if ((active0 & 0x800000000000L) != 0L)
                    return 16;
                return -1;
            case 4:
                if ((active0 & 0x800000000000L) != 0L)
                    return 15;
                if ((active0 & 0x400000000L) != 0L)
                    return 59;
                return -1;
            case 5:
                if ((active0 & 0x400000000L) != 0L)
                    return 58;
                if ((active0 & 0x800000000000L) != 0L)
                    return 14;
                return -1;
            case 6:
                if ((active0 & 0x800000000000L) != 0L)
                    return 13;
                if ((active0 & 0x400000000L) != 0L)
                    return 57;
                return -1;
            case 7:
                if ((active0 & 0x800000000000L) != 0L)
                    return 12;
                return -1;
            case 8:
                if ((active0 & 0x800000000000L) != 0L)
                    return 11;
                return -1;
            default:
                return -1;
                break;
        }
    }

    private int JjStartNfa_0(int pos, long active0)
    {
        return JjMoveNfa_0(JjStopStringLiteralDfa_0(pos, active0), pos + 1);
    }

    private int JjMoveStringLiteralDfa0_0()
    {
        switch (curChar)
        {
            case 40:
                return JjStopAtPos(0, 29);
            case 97:
                return JjMoveStringLiteralDfa1_0(0x80000000L);
            case 98:
                return JjMoveStringLiteralDfa1_0(0x100000000L);
            case 99:
                return JjMoveStringLiteralDfa1_0(0x400000000L);
            case 101:
                return JjMoveStringLiteralDfa1_0(0x800000000L);
            case 111:
                return JjMoveStringLiteralDfa1_0(0x301000000000L);
            case 112:
                return JjMoveStringLiteralDfa1_0(0x400000000000L);
            case 117:
                return JjMoveStringLiteralDfa1_0(0x800000000000L);
            case 119:
                return JjMoveStringLiteralDfa1_0(0x6000000000000L);
            default:
                return JjMoveNfa_0(0, 0);
                break;
        }
    }

    private int JjMoveStringLiteralDfa1_0(long active0)
    {
        try
        {
            curChar = input_stream.ReadChar();
        }
        catch (java.io.IOException e)
        {
            JjStopStringLiteralDfa_0(0, active0);
            return 1;
        }

        switch (curChar)
        {
            case 101:
                return JjMoveStringLiteralDfa2_0(active0, 0x100000000L);
            case 102:
                return JjMoveStringLiteralDfa2_0(active0, 0x80000000L);
            case 104:
                return JjMoveStringLiteralDfa2_0(active0, 0x400000000000L);
            case 105:
                return JjMoveStringLiteralDfa2_0(active0, 0x6000000000000L);
            case 110:
                return JjMoveStringLiteralDfa2_0(active0, 0x800000000000L);
            case 111:
                return JjMoveStringLiteralDfa2_0(active0, 0x400000000L);
            case 114:
                if ((active0 & 0x1000000000L) != 0L)
                {
                    jjmatchedKind = 36;
                    jjmatchedPos = 1;
                }

                return JjMoveStringLiteralDfa2_0(active0, 0x100000000000L);
            case 118:
                return JjMoveStringLiteralDfa2_0(active0, 0x200000000000L);
            case 120:
                return JjMoveStringLiteralDfa2_0(active0, 0x800000000L);
            default:
                break;
        }

        return JjStartNfa_0(0, active0);
    }

    private int JjMoveStringLiteralDfa2_0(long old0, long active0)
    {
        if (((active0 &= old0)) == 0L)
            return JjStartNfa_0(0, old0);
        try
        {
            curChar = input_stream.ReadChar();
        }
        catch (java.io.IOException e)
        {
            JjStopStringLiteralDfa_0(1, active0);
            return 2;
        }

        switch (curChar)
        {
            case 100:
                return JjMoveStringLiteralDfa3_0(active0, 0x100000000000L);
            case 101:
                return JjMoveStringLiteralDfa3_0(active0, 0x200000000000L);
            case 102:
                return JjMoveStringLiteralDfa3_0(active0, 0x100000000L);
            case 108:
                return JjMoveStringLiteralDfa3_0(active0, 0x2000000000000L);
            case 110:
                return JjMoveStringLiteralDfa3_0(active0, 0x400000000L);
            case 111:
                return JjMoveStringLiteralDfa3_0(active0, 0x800000000000L);
            case 114:
                return JjMoveStringLiteralDfa3_0(active0, 0x400000000000L);
            case 116:
                return JjMoveStringLiteralDfa3_0(active0, 0x4000880000000L);
            default:
                break;
        }

        return JjStartNfa_0(1, active0);
    }

    private int JjMoveStringLiteralDfa3_0(long old0, long active0)
    {
        if (((active0 &= old0)) == 0L)
            return JjStartNfa_0(1, old0);
        try
        {
            curChar = input_stream.ReadChar();
        }
        catch (java.io.IOException e)
        {
            JjStopStringLiteralDfa_0(2, active0);
            return 3;
        }

        switch (curChar)
        {
            case 97:
                return JjMoveStringLiteralDfa4_0(active0, 0x400000000000L);
            case 100:
                return JjMoveStringLiteralDfa4_0(active0, 0x2000000000000L);
            case 101:
                return JjMoveStringLiteralDfa4_0(active0, 0x100880000000L);
            case 104:
                return JjMoveStringLiteralDfa4_0(active0, 0x4000000000000L);
            case 111:
                return JjMoveStringLiteralDfa4_0(active0, 0x100000000L);
            case 114:
                return JjMoveStringLiteralDfa4_0(active0, 0xa00000000000L);
            case 116:
                return JjMoveStringLiteralDfa4_0(active0, 0x400000000L);
            default:
                break;
        }

        return JjStartNfa_0(2, active0);
    }

    private int JjMoveStringLiteralDfa4_0(long old0, long active0)
    {
        if (((active0 &= old0)) == 0L)
            return JjStartNfa_0(2, old0);
        try
        {
            curChar = input_stream.ReadChar();
        }
        catch (java.io.IOException e)
        {
            JjStopStringLiteralDfa_0(3, active0);
            return 4;
        }

        switch (curChar)
        {
            case 97:
                return JjMoveStringLiteralDfa5_0(active0, 0x400000000L);
            case 99:
                return JjMoveStringLiteralDfa5_0(active0, 0x2000000000000L);
            case 100:
                return JjMoveStringLiteralDfa5_0(active0, 0x800000000000L);
            case 105:
                return JjMoveStringLiteralDfa5_0(active0, 0x4000000000000L);
            case 108:
                return JjMoveStringLiteralDfa5_0(active0, 0x200000000000L);
            case 110:
                return JjMoveStringLiteralDfa5_0(active0, 0x800000000L);
            case 114:
                if ((active0 & 0x80000000L) != 0L)
                    return JjStopAtPos(4, 31);
                return JjMoveStringLiteralDfa5_0(active0, 0x100100000000L);
            case 115:
                return JjMoveStringLiteralDfa5_0(active0, 0x400000000000L);
            default:
                break;
        }

        return JjStartNfa_0(3, active0);
    }

    private int JjMoveStringLiteralDfa5_0(long old0, long active0)
    {
        if (((active0 &= old0)) == 0L)
            return JjStartNfa_0(3, old0);
        try
        {
            curChar = input_stream.ReadChar();
        }
        catch (java.io.IOException e)
        {
            JjStopStringLiteralDfa_0(4, active0);
            return 5;
        }

        switch (curChar)
        {
            case 97:
                return JjMoveStringLiteralDfa6_0(active0, 0x2200000000000L);
            case 100:
                if ((active0 & 0x800000000L) != 0L)
                    return JjStopAtPos(5, 35);
                break;
            case 101:
                if ((active0 & 0x100000000L) != 0L)
                    return JjStopAtPos(5, 32);
                else if ((active0 & 0x400000000000L) != 0L)
                    return JjStopAtPos(5, 46);
                return JjMoveStringLiteralDfa6_0(active0, 0x900000000000L);
            case 105:
                return JjMoveStringLiteralDfa6_0(active0, 0x400000000L);
            case 110:
                if ((active0 & 0x4000000000000L) != 0L)
                    return JjStopAtPos(5, 50);
                break;
            default:
                break;
        }

        return JjStartNfa_0(4, active0);
    }

    private int JjMoveStringLiteralDfa6_0(long old0, long active0)
    {
        if (((active0 &= old0)) == 0L)
            return JjStartNfa_0(4, old0);
        try
        {
            curChar = input_stream.ReadChar();
        }
        catch (java.io.IOException e)
        {
            JjStopStringLiteralDfa_0(5, active0);
            return 6;
        }

        switch (curChar)
        {
            case 100:
                if ((active0 & 0x100000000000L) != 0L)
                    return JjStopAtPos(6, 44);
                break;
            case 110:
                return JjMoveStringLiteralDfa7_0(active0, 0x400000000L);
            case 112:
                return JjMoveStringLiteralDfa7_0(active0, 0x200000000000L);
            case 114:
                return JjMoveStringLiteralDfa7_0(active0, 0x2800000000000L);
            default:
                break;
        }

        return JjStartNfa_0(5, active0);
    }

    private int JjMoveStringLiteralDfa7_0(long old0, long active0)
    {
        if (((active0 &= old0)) == 0L)
            return JjStartNfa_0(5, old0);
        try
        {
            curChar = input_stream.ReadChar();
        }
        catch (java.io.IOException e)
        {
            JjStopStringLiteralDfa_0(6, active0);
            return 7;
        }

        switch (curChar)
        {
            case 100:
                if ((active0 & 0x2000000000000L) != 0L)
                    return JjStopAtPos(7, 49);
                break;
            case 101:
                return JjMoveStringLiteralDfa8_0(active0, 0x800000000000L);
            case 105:
                return JjMoveStringLiteralDfa8_0(active0, 0x400000000L);
            case 112:
                return JjMoveStringLiteralDfa8_0(active0, 0x200000000000L);
            default:
                break;
        }

        return JjStartNfa_0(6, active0);
    }

    private int JjMoveStringLiteralDfa8_0(long old0, long active0)
    {
        if (((active0 &= old0)) == 0L)
            return JjStartNfa_0(6, old0);
        try
        {
            curChar = input_stream.ReadChar();
        }
        catch (java.io.IOException e)
        {
            JjStopStringLiteralDfa_0(7, active0);
            return 8;
        }

        switch (curChar)
        {
            case 100:
                if ((active0 & 0x800000000000L) != 0L)
                    return JjStartNfaWithStates_0(8, 47, 11);
                break;
            case 105:
                return JjMoveStringLiteralDfa9_0(active0, 0x200000000000L);
            case 110:
                return JjMoveStringLiteralDfa9_0(active0, 0x400000000L);
            default:
                break;
        }

        return JjStartNfa_0(7, active0);
    }

    private int JjMoveStringLiteralDfa9_0(long old0, long active0)
    {
        if (((active0 &= old0)) == 0L)
            return JjStartNfa_0(7, old0);
        try
        {
            curChar = input_stream.ReadChar();
        }
        catch (java.io.IOException e)
        {
            JjStopStringLiteralDfa_0(8, active0);
            return 9;
        }

        switch (curChar)
        {
            case 103:
                if ((active0 & 0x400000000L) != 0L)
                    return JjStopAtPos(9, 34);
                break;
            case 110:
                return JjMoveStringLiteralDfa10_0(active0, 0x200000000000L);
            default:
                break;
        }

        return JjStartNfa_0(8, active0);
    }

    private int JjMoveStringLiteralDfa10_0(long old0, long active0)
    {
        if (((active0 &= old0)) == 0L)
            return JjStartNfa_0(8, old0);
        try
        {
            curChar = input_stream.ReadChar();
        }
        catch (java.io.IOException e)
        {
            JjStopStringLiteralDfa_0(9, active0);
            return 10;
        }

        switch (curChar)
        {
            case 103:
                if ((active0 & 0x200000000000L) != 0L)
                    return JjStopAtPos(10, 45);
                break;
            default:
                break;
        }

        return JjStartNfa_0(9, active0);
    }

    private int JjStartNfaWithStates_0(int pos, int kind, int state)
    {
        jjmatchedKind = kind;
        jjmatchedPos = pos;
        try
        {
            curChar = input_stream.ReadChar();
        }
        catch (java.io.IOException e)
        {
            return pos + 1;
        }

        return JjMoveNfa_0(state, pos + 1);
    }

    private int JjMoveNfa_0(int startState, int curPos)
    {
        int startsAt = 0;
        jjnewStateCnt = 199;
        int i = 1;
        jjstateSet[0] = startState;
        int kind = 0x7fffffff;
        for (;;)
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
                            if ((0x100002600L & l) != 0L)
                                kind = 7;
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
                        case 18:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 34;
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 17;
                            break;
                        case 13:
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 29;
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 12;
                            break;
                        case 60:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 68;
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 59;
                            break;
                        case 19:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 35;
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 18;
                            break;
                        case 57:
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 65;
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 56;
                            break;
                        case 58:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 66;
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 57;
                            break;
                        case 59:
                            if (curChar == 105)
                                jjstateSet[jjnewStateCnt++] = 67;
                            if (curChar == 105)
                                jjstateSet[jjnewStateCnt++] = 58;
                            break;
                        case 61:
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 69;
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 60;
                            break;
                        case 14:
                            if (curChar == 114)
                                jjstateSet[jjnewStateCnt++] = 30;
                            if (curChar == 114)
                                jjstateSet[jjnewStateCnt++] = 13;
                            break;
                        case 62:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 70;
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 61;
                            break;
                        case 15:
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 31;
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 14;
                            break;
                        case 63:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 71;
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 62;
                            break;
                        case 16:
                            if (curChar == 100)
                                jjstateSet[jjnewStateCnt++] = 32;
                            if (curChar == 100)
                                jjstateSet[jjnewStateCnt++] = 15;
                            break;
                        case 0:
                            if (curChar == 109)
                            {
                                JjAddStates(6, 9);
                            }
                            else if (curChar == 110)
                            {
                                JjAddStates(10, 17);
                            }
                            else if (curChar == 97)
                            {
                                JjAddStates(18, 19);
                            }
                            else if (curChar == 99)
                            {
                                JjAddStates(20, 21);
                            }
                            else if (curChar == 102)
                            {
                                JjAddStates(22, 23);
                            }
                            else if (curChar == 117)
                            {
                                JjAddStates(24, 25);
                            }

                            break;
                        case 11:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 27;
                            else if (curChar == 78)
                                jjstateSet[jjnewStateCnt++] = 10;
                            break;
                        case 17:
                            if (curChar == 114)
                                jjstateSet[jjnewStateCnt++] = 33;
                            if (curChar == 114)
                                jjstateSet[jjnewStateCnt++] = 16;
                            break;
                        case 79:
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 83;
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 78;
                            break;
                        case 12:
                            if (curChar == 100)
                                jjstateSet[jjnewStateCnt++] = 28;
                            if (curChar == 100)
                                jjstateSet[jjnewStateCnt++] = 11;
                            break;
                        case 1:
                            if (curChar == 117)
                            {
                                JjAddStates(24, 25);
                            }

                            break;
                        case 2:
                            if (curChar == 115 && kind > 48)
                                kind = 48;
                            break;
                        case 3:
                        case 20:
                            if (curChar == 112)
                            {
                                JjCheckNAdd(2);
                            }

                            break;
                        case 4:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 3;
                            break;
                        case 5:
                            if (curChar == 108)
                                jjstateSet[jjnewStateCnt++] = 4;
                            break;
                        case 6:
                            if (curChar == 114)
                                jjstateSet[jjnewStateCnt++] = 5;
                            break;
                        case 7:
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 6;
                            break;
                        case 8:
                            if (curChar == 118)
                                jjstateSet[jjnewStateCnt++] = 7;
                            break;
                        case 9:
                            if (curChar == 79)
                                jjstateSet[jjnewStateCnt++] = 8;
                            break;
                        case 10:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 9;
                            break;
                        case 21:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 20;
                            break;
                        case 22:
                            if (curChar == 108)
                                jjstateSet[jjnewStateCnt++] = 21;
                            break;
                        case 23:
                            if (curChar == 114)
                                jjstateSet[jjnewStateCnt++] = 22;
                            break;
                        case 24:
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 23;
                            break;
                        case 25:
                            if (curChar == 118)
                                jjstateSet[jjnewStateCnt++] = 24;
                            break;
                        case 26:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 25;
                            break;
                        case 27:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 26;
                            break;
                        case 28:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 27;
                            break;
                        case 29:
                            if (curChar == 100)
                                jjstateSet[jjnewStateCnt++] = 28;
                            break;
                        case 30:
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 29;
                            break;
                        case 31:
                            if (curChar == 114)
                                jjstateSet[jjnewStateCnt++] = 30;
                            break;
                        case 32:
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 31;
                            break;
                        case 33:
                            if (curChar == 100)
                                jjstateSet[jjnewStateCnt++] = 32;
                            break;
                        case 34:
                            if (curChar == 114)
                                jjstateSet[jjnewStateCnt++] = 33;
                            break;
                        case 35:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 34;
                            break;
                        case 36:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 35;
                            break;
                        case 37:
                            if (curChar == 102)
                            {
                                JjAddStates(22, 23);
                            }

                            break;
                        case 38:
                            if (curChar == 109 && kind > 37)
                                kind = 37;
                            break;
                        case 39:
                        case 46:
                            if (curChar == 114)
                            {
                                JjCheckNAdd(38);
                            }

                            break;
                        case 40:
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 39;
                            break;
                        case 41:
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 40;
                            break;
                        case 42:
                            if (curChar == 121)
                                jjstateSet[jjnewStateCnt++] = 41;
                            break;
                        case 43:
                            if (curChar == 122)
                                jjstateSet[jjnewStateCnt++] = 42;
                            break;
                        case 44:
                            if (curChar == 122)
                                jjstateSet[jjnewStateCnt++] = 43;
                            break;
                        case 45:
                            if (curChar == 117)
                                jjstateSet[jjnewStateCnt++] = 44;
                            break;
                        case 47:
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 46;
                            break;
                        case 48:
                            if (curChar == 84)
                                jjstateSet[jjnewStateCnt++] = 47;
                            break;
                        case 49:
                            if (curChar == 121)
                                jjstateSet[jjnewStateCnt++] = 48;
                            break;
                        case 50:
                            if (curChar == 122)
                                jjstateSet[jjnewStateCnt++] = 49;
                            break;
                        case 51:
                            if (curChar == 122)
                                jjstateSet[jjnewStateCnt++] = 50;
                            break;
                        case 52:
                            if (curChar == 117)
                                jjstateSet[jjnewStateCnt++] = 51;
                            break;
                        case 53:
                            if (curChar == 99)
                            {
                                JjAddStates(20, 21);
                            }

                            break;
                        case 54:
                            if (curChar == 121 && kind > 33)
                                kind = 33;
                            break;
                        case 55:
                            if (curChar == 66)
                            {
                                JjCheckNAdd(54);
                            }

                            break;
                        case 56:
                            if (curChar == 100)
                                jjstateSet[jjnewStateCnt++] = 55;
                            break;
                        case 64:
                            if (curChar == 98)
                            {
                                JjCheckNAdd(54);
                            }

                            break;
                        case 65:
                            if (curChar == 100)
                                jjstateSet[jjnewStateCnt++] = 64;
                            break;
                        case 66:
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 65;
                            break;
                        case 67:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 66;
                            break;
                        case 68:
                            if (curChar == 105)
                                jjstateSet[jjnewStateCnt++] = 67;
                            break;
                        case 69:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 68;
                            break;
                        case 70:
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 69;
                            break;
                        case 71:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 70;
                            break;
                        case 72:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 71;
                            break;
                        case 73:
                            if (curChar == 97)
                            {
                                JjAddStates(18, 19);
                            }

                            break;
                        case 74:
                            if (curChar == 116 && kind > 30)
                                kind = 30;
                            break;
                        case 75:
                        case 80:
                            if (curChar == 115)
                            {
                                JjCheckNAdd(74);
                            }

                            break;
                        case 76:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 75;
                            break;
                        case 77:
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 76;
                            break;
                        case 78:
                            if (curChar == 108)
                                jjstateSet[jjnewStateCnt++] = 77;
                            break;
                        case 81:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 80;
                            break;
                        case 82:
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 81;
                            break;
                        case 83:
                            if (curChar == 76)
                                jjstateSet[jjnewStateCnt++] = 82;
                            break;
                        case 84:
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 83;
                            break;
                        case 85:
                            if (curChar == 110)
                            {
                                JjAddStates(10, 17);
                            }

                            break;
                        case 86:
                            if (curChar == 103 && kind > 40)
                                kind = 40;
                            break;
                        case 87:
                        case 99:
                            if (curChar == 110)
                            {
                                JjCheckNAdd(86);
                            }

                            break;
                        case 88:
                            if (curChar == 105)
                                jjstateSet[jjnewStateCnt++] = 87;
                            break;
                        case 89:
                            if (curChar == 112)
                                jjstateSet[jjnewStateCnt++] = 88;
                            break;
                        case 90:
                            if (curChar == 112)
                                jjstateSet[jjnewStateCnt++] = 89;
                            break;
                        case 91:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 90;
                            break;
                        case 92:
                            if (curChar == 108)
                                jjstateSet[jjnewStateCnt++] = 91;
                            break;
                        case 93:
                            if (curChar == 114)
                                jjstateSet[jjnewStateCnt++] = 92;
                            break;
                        case 94:
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 93;
                            break;
                        case 95:
                            if (curChar == 118)
                                jjstateSet[jjnewStateCnt++] = 94;
                            break;
                        case 96:
                            if (curChar == 79)
                                jjstateSet[jjnewStateCnt++] = 95;
                            break;
                        case 97:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 96;
                            break;
                        case 98:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 97;
                            break;
                        case 100:
                            if (curChar == 105)
                                jjstateSet[jjnewStateCnt++] = 99;
                            break;
                        case 101:
                            if (curChar == 112)
                                jjstateSet[jjnewStateCnt++] = 100;
                            break;
                        case 102:
                            if (curChar == 112)
                                jjstateSet[jjnewStateCnt++] = 101;
                            break;
                        case 103:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 102;
                            break;
                        case 104:
                            if (curChar == 108)
                                jjstateSet[jjnewStateCnt++] = 103;
                            break;
                        case 105:
                            if (curChar == 114)
                                jjstateSet[jjnewStateCnt++] = 104;
                            break;
                        case 106:
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 105;
                            break;
                        case 107:
                            if (curChar == 118)
                                jjstateSet[jjnewStateCnt++] = 106;
                            break;
                        case 108:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 107;
                            break;
                        case 109:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 108;
                            break;
                        case 110:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 109;
                            break;
                        case 111:
                            if (curChar == 121 && kind > 41)
                                kind = 41;
                            break;
                        case 112:
                            if (curChar == 66)
                            {
                                JjCheckNAdd(111);
                            }

                            break;
                        case 113:
                            if (curChar == 100)
                                jjstateSet[jjnewStateCnt++] = 112;
                            break;
                        case 114:
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 113;
                            break;
                        case 115:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 114;
                            break;
                        case 116:
                            if (curChar == 105)
                                jjstateSet[jjnewStateCnt++] = 115;
                            break;
                        case 117:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 116;
                            break;
                        case 118:
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 117;
                            break;
                        case 119:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 118;
                            break;
                        case 120:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 119;
                            break;
                        case 121:
                            if (curChar == 67)
                                jjstateSet[jjnewStateCnt++] = 120;
                            break;
                        case 122:
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 121;
                            break;
                        case 123:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 122;
                            break;
                        case 124:
                            if (curChar == 98)
                            {
                                JjCheckNAdd(111);
                            }

                            break;
                        case 125:
                            if (curChar == 100)
                                jjstateSet[jjnewStateCnt++] = 124;
                            break;
                        case 126:
                            if (curChar == 101)
                                jjstateSet[jjnewStateCnt++] = 125;
                            break;
                        case 127:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 126;
                            break;
                        case 128:
                            if (curChar == 105)
                                jjstateSet[jjnewStateCnt++] = 127;
                            break;
                        case 129:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 128;
                            break;
                        case 130:
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 129;
                            break;
                        case 131:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 130;
                            break;
                        case 132:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 131;
                            break;
                        case 133:
                            if (curChar == 99)
                                jjstateSet[jjnewStateCnt++] = 132;
                            break;
                        case 134:
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 133;
                            break;
                        case 135:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 134;
                            break;
                        case 136:
                            if (curChar == 103 && kind > 42)
                                kind = 42;
                            break;
                        case 137:
                        case 148:
                            if (curChar == 110)
                            {
                                JjCheckNAdd(136);
                            }

                            break;
                        case 138:
                            if (curChar == 105)
                                jjstateSet[jjnewStateCnt++] = 137;
                            break;
                        case 139:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 138;
                            break;
                        case 140:
                            if (curChar == 105)
                                jjstateSet[jjnewStateCnt++] = 139;
                            break;
                        case 141:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 140;
                            break;
                        case 142:
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 141;
                            break;
                        case 143:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 142;
                            break;
                        case 144:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 143;
                            break;
                        case 145:
                            if (curChar == 67)
                                jjstateSet[jjnewStateCnt++] = 144;
                            break;
                        case 146:
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 145;
                            break;
                        case 147:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 146;
                            break;
                        case 149:
                            if (curChar == 105)
                                jjstateSet[jjnewStateCnt++] = 148;
                            break;
                        case 150:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 149;
                            break;
                        case 151:
                            if (curChar == 105)
                                jjstateSet[jjnewStateCnt++] = 150;
                            break;
                        case 152:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 151;
                            break;
                        case 153:
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 152;
                            break;
                        case 154:
                            if (curChar == 110)
                                jjstateSet[jjnewStateCnt++] = 153;
                            break;
                        case 155:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 154;
                            break;
                        case 156:
                            if (curChar == 99)
                                jjstateSet[jjnewStateCnt++] = 155;
                            break;
                        case 157:
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 156;
                            break;
                        case 158:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 157;
                            break;
                        case 159:
                            if (curChar == 110 && kind > 43)
                                kind = 43;
                            break;
                        case 160:
                        case 167:
                            if (curChar == 105)
                            {
                                JjCheckNAdd(159);
                            }

                            break;
                        case 161:
                            if (curChar == 104)
                                jjstateSet[jjnewStateCnt++] = 160;
                            break;
                        case 162:
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 161;
                            break;
                        case 163:
                            if (curChar == 105)
                                jjstateSet[jjnewStateCnt++] = 162;
                            break;
                        case 164:
                            if (curChar == 87)
                                jjstateSet[jjnewStateCnt++] = 163;
                            break;
                        case 165:
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 164;
                            break;
                        case 166:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 165;
                            break;
                        case 168:
                            if (curChar == 104)
                                jjstateSet[jjnewStateCnt++] = 167;
                            break;
                        case 169:
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 168;
                            break;
                        case 170:
                            if (curChar == 105)
                                jjstateSet[jjnewStateCnt++] = 169;
                            break;
                        case 171:
                            if (curChar == 119)
                                jjstateSet[jjnewStateCnt++] = 170;
                            break;
                        case 172:
                            if (curChar == 116)
                                jjstateSet[jjnewStateCnt++] = 171;
                            break;
                        case 173:
                            if (curChar == 111)
                                jjstateSet[jjnewStateCnt++] = 172;
                            break;
                        case 174:
                            if (curChar == 109)
                            {
                                JjAddStates(6, 9);
                            }

                            break;
                        case 175:
                            if (curChar == 115 && kind > 38)
                                kind = 38;
                            break;
                        case 176:
                        case 181:
                            if (curChar == 112)
                            {
                                JjCheckNAdd(175);
                            }

                            break;
                        case 177:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 176;
                            break;
                        case 178:
                            if (curChar == 103)
                                jjstateSet[jjnewStateCnt++] = 177;
                            break;
                        case 179:
                            if (curChar == 120)
                                jjstateSet[jjnewStateCnt++] = 178;
                            break;
                        case 180:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 179;
                            break;
                        case 182:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 181;
                            break;
                        case 183:
                            if (curChar == 71)
                                jjstateSet[jjnewStateCnt++] = 182;
                            break;
                        case 184:
                            if (curChar == 120)
                                jjstateSet[jjnewStateCnt++] = 183;
                            break;
                        case 185:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 184;
                            break;
                        case 186:
                            if (curChar == 104 && kind > 39)
                                kind = 39;
                            break;
                        case 187:
                        case 193:
                            if (curChar == 116)
                            {
                                JjCheckNAdd(186);
                            }

                            break;
                        case 188:
                            if (curChar == 100)
                                jjstateSet[jjnewStateCnt++] = 187;
                            break;
                        case 189:
                            if (curChar == 105)
                                jjstateSet[jjnewStateCnt++] = 188;
                            break;
                        case 190:
                            if (curChar == 119)
                                jjstateSet[jjnewStateCnt++] = 189;
                            break;
                        case 191:
                            if (curChar == 120)
                                jjstateSet[jjnewStateCnt++] = 190;
                            break;
                        case 192:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 191;
                            break;
                        case 194:
                            if (curChar == 100)
                                jjstateSet[jjnewStateCnt++] = 193;
                            break;
                        case 195:
                            if (curChar == 105)
                                jjstateSet[jjnewStateCnt++] = 194;
                            break;
                        case 196:
                            if (curChar == 87)
                                jjstateSet[jjnewStateCnt++] = 195;
                            break;
                        case 197:
                            if (curChar == 120)
                                jjstateSet[jjnewStateCnt++] = 196;
                            break;
                        case 198:
                            if (curChar == 97)
                                jjstateSet[jjnewStateCnt++] = 197;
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
                            if (JjCanMove_0(hiByte, i1, i2, l1, l2) && kind > 7)
                                kind = 7;
                            break;
                        default:
                            if (i1 == 0 || l1 == 0 || i2 == 0 || l2 == 0)
                                break;
                            else
                                break;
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
            if ((i = jjnewStateCnt) == (startsAt = 199 - (jjnewStateCnt = startsAt)))
                return curPos;
            try
            {
                curChar = input_stream.ReadChar();
            }
            catch (java.io.IOException e)
            {
                return curPos;
            }
        }
    }

    private int JjStopStringLiteralDfa_1(int pos, long active0)
    {
        switch (pos)
        {
            case 0:
                if ((active0 & 0x8000000000000L) != 0L)
                {
                    jjmatchedKind = 55;
                    return 6;
                }

                return -1;
            default:
                return -1;
                break;
        }
    }

    private int JjStartNfa_1(int pos, long active0)
    {
        return JjMoveNfa_1(JjStopStringLiteralDfa_1(pos, active0), pos + 1);
    }

    private int JjMoveStringLiteralDfa0_1()
    {
        switch (curChar)
        {
            case 84:
                return JjMoveStringLiteralDfa1_1(0x8000000000000L);
            case 93:
                return JjStopAtPos(0, 52);
            case 125:
                return JjStopAtPos(0, 53);
            default:
                return JjMoveNfa_1(0, 0);
                break;
        }
    }

    private int JjMoveStringLiteralDfa1_1(long active0)
    {
        try
        {
            curChar = input_stream.ReadChar();
        }
        catch (java.io.IOException e)
        {
            JjStopStringLiteralDfa_1(0, active0);
            return 1;
        }

        switch (curChar)
        {
            case 79:
                if ((active0 & 0x8000000000000L) != 0L)
                    return JjStartNfaWithStates_1(1, 51, 6);
                break;
            default:
                break;
        }

        return JjStartNfa_1(0, active0);
    }

    private int JjStartNfaWithStates_1(int pos, int kind, int state)
    {
        jjmatchedKind = kind;
        jjmatchedPos = pos;
        try
        {
            curChar = input_stream.ReadChar();
        }
        catch (java.io.IOException e)
        {
            return pos + 1;
        }

        return JjMoveNfa_1(state, pos + 1);
    }

    private int JjMoveNfa_1(int startState, int curPos)
    {
        int startsAt = 0;
        jjnewStateCnt = 7;
        int i = 1;
        jjstateSet[0] = startState;
        int kind = 0x7fffffff;
        for (;;)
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
                            if ((0xfffffffeffffffffL & l) != 0L)
                            {
                                if (kind > 55)
                                    kind = 55;
                                {
                                    JjCheckNAdd(6);
                                }
                            }

                            if ((0x100002600L & l) != 0L)
                            {
                                if (kind > 7)
                                    kind = 7;
                            }
                            else if (curChar == 34)
                            {
                                JjCheckNAddTwoStates(2, 4);
                            }

                            break;
                        case 1:
                            if (curChar == 34)
                            {
                                JjCheckNAddTwoStates(2, 4);
                            }

                            break;
                        case 2:
                            if ((0xfffffffbffffffffL & l) != 0L)
                            {
                                JjCheckNAddStates(26, 28);
                            }

                            break;
                        case 3:
                            if (curChar == 34)
                            {
                                JjCheckNAddStates(26, 28);
                            }

                            break;
                        case 5:
                            if (curChar == 34 && kind > 54)
                                kind = 54;
                            break;
                        case 6:
                            if ((0xfffffffeffffffffL & l) == 0L)
                                break;
                            if (kind > 55)
                                kind = 55;
                        {
                            JjCheckNAdd(6);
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
                        case 6:
                            if ((0xdfffffffdfffffffL & l) == 0L)
                                break;
                            if (kind > 55)
                                kind = 55;
                        {
                            JjCheckNAdd(6);
                        }

                            break;
                        case 2:
                        {
                            JjAddStates(26, 28);
                        }

                            break;
                        case 4:
                            if (curChar == 92)
                                jjstateSet[jjnewStateCnt++] = 3;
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
                            if (JjCanMove_0(hiByte, i1, i2, l1, l2))
                            {
                                if (kind > 7)
                                    kind = 7;
                            }

                            if (JjCanMove_1(hiByte, i1, i2, l1, l2))
                            {
                                if (kind > 55)
                                    kind = 55;
                                {
                                    JjCheckNAdd(6);
                                }
                            }

                            break;
                        case 2:
                            if (JjCanMove_1(hiByte, i1, i2, l1, l2))
                            {
                                JjAddStates(26, 28);
                            }

                            break;
                        case 6:
                            if (!JjCanMove_1(hiByte, i1, i2, l1, l2))
                                break;
                            if (kind > 55)
                                kind = 55;
                        {
                            JjCheckNAdd(6);
                        }

                            break;
                        default:
                            if (i1 == 0 || l1 == 0 || i2 == 0 || l2 == 0)
                                break;
                            else
                                break;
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
            if ((i = jjnewStateCnt) == (startsAt = 7 - (jjnewStateCnt = startsAt)))
                return curPos;
            try
            {
                curChar = input_stream.ReadChar();
            }
            catch (java.io.IOException e)
            {
                return curPos;
            }
        }
    }

    /// <summary>
    /// Token literal values.
    /// </summary>
    public static readonly string[] jjstrLiteralImages = new[]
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
        "fn:",
        "+",
        "-",
        ")",
        ":",
        "=",
        "<",
        "<=",
        ">",
        ">=",
        "^",
        "~",
        null,
        null,
        null,
        null,
        "[",
        "{",
        "(",
        null,
        "after",
        "before",
        null,
        "containing",
        "extend",
        "or",
        null,
        null,
        null,
        null,
        null,
        null,
        null,
        "ordered",
        "overlapping",
        "phrase",
        "unordered",
        null,
        "wildcard",
        "within",
        "TO",
        "]",
        "}",
        null,
        null,
        "@"
    };
    protected virtual Token JjFillToken()
    {
        Token t;
        string curTokenImage;
        int beginLine;
        int endLine;
        int beginColumn;
        int endColumn;
        string im = jjstrLiteralImages[jjmatchedKind];
        curTokenImage = (im == null) ? input_stream.GetImage() : im;
        beginLine = input_stream.GetBeginLine();
        beginColumn = input_stream.GetBeginColumn();
        endLine = input_stream.GetEndLine();
        endColumn = input_stream.GetEndColumn();
        t = Token.NewToken(jjmatchedKind, curTokenImage);
        t.beginLine = beginLine;
        t.endLine = endLine;
        t.beginColumn = beginColumn;
        t.endColumn = endColumn;
        return t;
    }

    internal static readonly int[] jjnextStates = new[]
    {
        28,
        30,
        31,
        15,
        16,
        18,
        180,
        185,
        192,
        198,
        98,
        110,
        123,
        135,
        147,
        158,
        166,
        173,
        79,
        84,
        63,
        72,
        45,
        52,
        19,
        36,
        2,
        4,
        5
    };
    private static bool JjCanMove_0(int hiByte, int i1, int i2, long l1, long l2)
    {
        switch (hiByte)
        {
            case 48:
                return ((jjbitVec0[i2] & l2) != 0L);
            default:
                return false;
                break;
        }
    }

    private static bool JjCanMove_1(int hiByte, int i1, int i2, long l1, long l2)
    {
        switch (hiByte)
        {
            case 0:
                return ((jjbitVec3[i2] & l2) != 0L);
            default:
                if ((jjbitVec1[i1] & l1) != 0L)
                    return true;
                return false;
                break;
        }
    }

    private static bool JjCanMove_2(int hiByte, int i1, int i2, long l1, long l2)
    {
        switch (hiByte)
        {
            case 0:
                return ((jjbitVec3[i2] & l2) != 0L);
            case 48:
                return ((jjbitVec1[i2] & l2) != 0L);
            default:
                if ((jjbitVec4[i1] & l1) != 0L)
                    return true;
                return false;
                break;
        }
    }

    internal int curLexState = 2;
    internal int defaultLexState = 2;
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
        EOFLoop:
            for (;;)
            {
                try
                {
                    curChar = input_stream.BeginToken();
                }
                catch (Exception e)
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
                    case 2:
                        jjmatchedKind = 0x7fffffff;
                        jjmatchedPos = 0;
                        curPos = JjMoveStringLiteralDfa0_2();
                        break;
                }

                if (jjmatchedKind != 0x7fffffff)
                {
                    if (jjmatchedPos + 1 < curPos)
                        input_stream.Backup(curPos - jjmatchedPos - 1);
                    if ((jjtoToken[jjmatchedKind >> 6] & (1L << (jjmatchedKind & 63))) != 0L)
                    {
                        matchedToken = JjFillToken();
                        if (jjnewLexState[jjmatchedKind] != -1)
                            curLexState = jjnewLexState[jjmatchedKind];
                        return matchedToken;
                    }
                    else
                    {
                        if (jjnewLexState[jjmatchedKind] != -1)
                            curLexState = jjnewLexState[jjmatchedKind];
                        continue;
                    }
                }

                int error_line = input_stream.GetEndLine();
                int error_column = input_stream.GetEndColumn();
                string error_after = null;
                bool EOFSeen = false;
                try
                {
                    input_stream.ReadChar();
                    input_stream.Backup(1);
                }
                catch (java.io.IOException e1)
                {
                    EOFSeen = true;
                    error_after = curPos <= 1 ? "" : input_stream.GetImage();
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
                    error_after = curPos <= 1 ? "" : input_stream.GetImage();
                }

                throw new TokenMgrError(EOFSeen, curLexState, error_line, error_column, error_after, curChar, TokenMgrError.LEXICAL_ERROR);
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
        jjimageLen += (lengthOfMatch = jjmatchedPos + 1);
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
    public StandardSyntaxParserTokenManager(CharStream stream)
    {
        input_stream = stream;
    }

    /// <summary>
    /// Constructor.
    /// </summary>
    public StandardSyntaxParserTokenManager(CharStream stream, int lexState)
    {
        ReInit(stream);
        SwitchTo(lexState);
    }

    public virtual void ReInit(CharStream stream)
    {
        jjmatchedPos = jjnewStateCnt = 0;
        curLexState = defaultLexState;
        input_stream = stream;
        ReInitRounds();
    }

    private void ReInitRounds()
    {
        int i;
        jjround = 0x80000001;
        for (i = 199; i-- > 0;)
            jjrounds[i] = 0x80000000;
    }

    /// <summary>
    /// Reinitialise parser.
    /// </summary>
    public virtual void ReInit(CharStream stream, int lexState)
    {
        ReInit(stream);
        SwitchTo(lexState);
    }

    /// <summary>
    /// Switch to specified lex state.
    /// </summary>
    public virtual void SwitchTo(int lexState)
    {
        if (lexState >= 3 || lexState < 0)
            throw new TokenMgrError("Error: Ignoring invalid lexical state : " + lexState + ". State unchanged.", TokenMgrError.INVALID_LEXICAL_STATE);
        else
            curLexState = lexState;
    }

    /// <summary>
    /// Lexer state names.
    /// </summary>
    public static readonly string[] lexStateNames = new[]
    {
        "Function",
        "Range",
        "DEFAULT"
    };
    /// <summary>
    /// Lex State array.
    /// </summary>
    public static readonly int[] jjnewLexState = new[]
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
        0,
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
        1,
        1,
        2,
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
        -1,
        -1,
        -1,
        -1,
        -1,
        2,
        2,
        -1,
        -1,
        -1
    };
    internal static readonly long[] jjtoToken = new[]
    {
        0x1ffffffffffff01L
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
    protected CharStream input_stream;
    private readonly int[] jjrounds = new int[199];
    private readonly int[] jjstateSet = new int[2 * 199];
    private readonly StringBuilder jjimage = new StringBuilder();
    private StringBuilder image = jjimage;
    private int jjimageLen;
    private int lengthOfMatch;
    protected int curChar;
}