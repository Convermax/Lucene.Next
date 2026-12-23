using Lucene.Internal.Hppc;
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

namespace Lucene.Util.Automaton;
public sealed class UTF32ToUTF8
{
    // Unicode boundaries for UTF8 bytes 1,2,3,4
    private static readonly int[] startCodes = new int[]
    {
        0,
        128,
        2048,
        65536
    };
    private static readonly int[] endCodes = new int[]
    {
        127,
        2047,
        65535,
        1114111
    };
    private static readonly byte[] MASKS = new byte[8];
    static UTF32ToUTF8()
    {
        for (int i = 0; i < 7; i++)
        {
            MASKS[i + 1] = (byte)(((2 << i) - 1));
        }
    }

    // Represents one of the N utf8 bytes that (in sequence)
    // define a code point.  value is the byte value; bits is
    // how many bits are "used" by utf8 at that byte
    private class UTF8Byte
    {
        internal byte value;
        internal byte bits;
    }

    // Holds a single code point, as a sequence of 1-4 utf8 bytes:
    // TODO: maybe move to UnicodeUtil?
    private class UTF8Sequence
    {
        private readonly UTF8Byte[] bytes;
        internal int len;
        public UTF8Sequence()
        {
            bytes = new UTF8Byte[4];
            for (int i = 0; i < 4; i++)
            {
                bytes[i] = new UTF8Byte();
            }
        }

        public virtual int ByteAt(int idx)
        {
            return bytes[idx].value & 0xFF;
        }

        public virtual int NumBits(int idx)
        {
            return bytes[idx].bits;
        }

        internal void Set(int code)
        {
            if (code < 128)
            {
                // 0xxxxxxx
                bytes[0].value = (byte)(code);
                bytes[0].bits = 7;
                len = 1;
            }
            else if (code < 2048)
            {
                // 110yyyxx 10xxxxxx
                bytes[0].value = (byte)(((6 << 5) | (code >> 6)));
                bytes[0].bits = 5;
                SetRest(code, 1);
                len = 2;
            }
            else if (code < 65536)
            {
                // 1110yyyy 10yyyyxx 10xxxxxx
                bytes[0].value = (byte)(((14 << 4) | (code >> 12)));
                bytes[0].bits = 4;
                SetRest(code, 2);
                len = 3;
            }
            else
            {
                // 11110zzz 10zzyyyy 10yyyyxx 10xxxxxx
                bytes[0].value = (byte)(((30 << 3) | (code >> 18)));
                bytes[0].bits = 3;
                SetRest(code, 3);
                len = 4;
            }
        }

        // Only set first byte value for tmp utf8.
        internal void SetFirstByte(int code)
        {
            if (code < 128)
            {
                // 0xxxxxxx
                bytes[0].value = (byte)(code);
                len = 1;
            }
            else if (code < 2048)
            {
                // 110yyyxx 10xxxxxx
                bytes[0].value = (byte)(((6 << 5) | (code >> 6)));
                len = 2;
            }
            else if (code < 65536)
            {
                // 1110yyyy 10yyyyxx 10xxxxxx
                bytes[0].value = (byte)(((14 << 4) | (code >> 12)));
                len = 3;
            }
            else
            {
                // 11110zzz 10zzyyyy 10yyyyxx 10xxxxxx
                bytes[0].value = (byte)(((30 << 3) | (code >> 18)));
                len = 4;
            }
        }

        private void SetRest(int code, int numBytes)
        {
            for (int i = 0; i < numBytes; i++)
            {
                bytes[numBytes - i].value = (byte)((128 | (code & MASKS[6])));
                bytes[numBytes - i].bits = 6;
                code = code >> 6;
            }
        }

        public override string ToString()
        {
            StringBuilder b = new StringBuilder();
            for (int i = 0; i < len; i++)
            {
                if (i > 0)
                {
                    b.Append(' ');
                }

                b.Append(Integer.ToBinaryString(ByteAt(i)));
            }

            return b.ToString();
        }
    }

    /// <summary>
    /// Sole constructor.
    /// </summary>
    public UTF32ToUTF8()
    {
    }

    private readonly UTF8Sequence startUTF8 = new UTF8Sequence();
    private readonly UTF8Sequence endUTF8 = new UTF8Sequence();
    private readonly UTF8Sequence tmpUTF8a = new UTF8Sequence();
    private readonly UTF8Sequence tmpUTF8b = new UTF8Sequence();
    // Builds necessary utf8 edges between start & end
    internal void ConvertOneEdge(int start, int end, int startCodePoint, int endCodePoint)
    {
        startUTF8.Set(startCodePoint);
        endUTF8.Set(endCodePoint);
        Build(start, end, startUTF8, endUTF8, 0);
    }

    private void Build(int start, int end, UTF8Sequence startUTF8, UTF8Sequence endUTF8, int upto)
    {
        // Break into start, middle, end:
        if (startUTF8.ByteAt(upto) == endUTF8.ByteAt(upto))
        {
            // Degen case: lead with the same byte:
            if (upto == startUTF8.len - 1 && upto == endUTF8.len - 1)
            {
                // Super degen: just single edge, one UTF8 byte:
                utf8.AddTransition(start, end, startUTF8.ByteAt(upto), endUTF8.ByteAt(upto));
                return;
            }
            else
            {
                if (Asserts.Enabled && !(startUTF8.len > upto + 1))
                    throw new InvalidOperationException("startUTF8.len>upto+1");
                if (Asserts.Enabled && !(endUTF8.len > upto + 1))
                    throw new InvalidOperationException("endUTF8.len>upto+1");
                int n = utf8.CreateState();
                // Single value leading edge
                utf8.AddTransition(start, n, startUTF8.ByteAt(upto));
                // Recurse for the rest
                Build(n, end, startUTF8, endUTF8, 1 + upto);
            }
        }
        else if (startUTF8.len == endUTF8.len)
        {
            if (upto == startUTF8.len - 1)
            {
                utf8.AddTransition(start, end, startUTF8.ByteAt(upto), endUTF8.ByteAt(upto));
            }
            else
            {
                Start(start, end, startUTF8, upto, false);
                if (endUTF8.ByteAt(upto) - startUTF8.ByteAt(upto) > 1)
                {
                    // There is a middle
                    All(start, end, startUTF8.ByteAt(upto) + 1, endUTF8.ByteAt(upto) - 1, startUTF8.len - upto - 1);
                }

                End(start, end, endUTF8, upto, false);
            }
        }
        else
        {
            // start
            Start(start, end, startUTF8, upto, true);
            // possibly middle, spanning multiple num bytes
            int byteCount = 1 + startUTF8.len - upto;
            int limit = endUTF8.len - upto;
            while (byteCount < limit)
            {
                tmpUTF8a.SetFirstByte(startCodes[byteCount - 1]);
                tmpUTF8b.SetFirstByte(endCodes[byteCount - 1]);
                All(start, end, tmpUTF8a.ByteAt(0), tmpUTF8b.ByteAt(0), tmpUTF8a.len - 1);
                byteCount++;
            }

            // end
            End(start, end, endUTF8, upto, true);
        }
    }

    private void Start(int start, int end, UTF8Sequence startUTF8, int upto, bool doAll)
    {
        if (upto == startUTF8.len - 1)
        {
            // Done recursing
            utf8.AddTransition(start, end, startUTF8.ByteAt(upto), startUTF8.ByteAt(upto) | MASKS[startUTF8.NumBits(upto)]); // type=start
        }
        else
        {
            int n = utf8.CreateState();
            utf8.AddTransition(start, n, startUTF8.ByteAt(upto));
            Start(n, end, startUTF8, 1 + upto, true);
            int endCode = startUTF8.ByteAt(upto) | MASKS[startUTF8.NumBits(upto)];
            if (doAll && startUTF8.ByteAt(upto) != endCode)
            {
                All(start, end, startUTF8.ByteAt(upto) + 1, endCode, startUTF8.len - upto - 1);
            }
        }
    }

    private void End(int start, int end, UTF8Sequence endUTF8, int upto, bool doAll)
    {
        if (upto == endUTF8.len - 1)
        {
            // Done recursing
            utf8.AddTransition(start, end, endUTF8.ByteAt(upto) & (~MASKS[endUTF8.NumBits(upto)]), endUTF8.ByteAt(upto));
        }
        else
        {
            int startCode;
            // GH-ISSUE#12472: UTF-8 special case for the different start byte of the different
            // length=2,3,4
            if (endUTF8.len == 2)
            {
                // the upto==1 case will be handled by the first if above
                if (Asserts.Enabled && !(upto == 0))
                    throw new InvalidOperationException("upto==0");
                // the first length=2 UTF8 Unicode character is C2 80,
                // so we must special case 0xC2 as the 1st byte.
                startCode = 0xC2;
            }
            else if (endUTF8.len == 3 && upto == 1 && endUTF8.ByteAt(0) == 0xE0)
            {
                // the first length=3 UTF8 Unicode character is E0 A0 80,
                // so we must special case 0xA0 as the 2nd byte when E0 was the first byte of endUTF8.
                startCode = 0xA0;
            }
            else if (endUTF8.len == 4 && upto == 1 && endUTF8.ByteAt(0) == 0xF0)
            {
                // the first length=4 UTF8 Unicode character is F0 90 80 80,
                // so we must special case 0x90 as the 2nd byte when F0 was the first byte of endUTF8.
                startCode = 0x90;
            }
            else
            {
                startCode = endUTF8.ByteAt(upto) & (~MASKS[endUTF8.NumBits(upto)]);
            }

            if (doAll && endUTF8.ByteAt(upto) != startCode)
            {
                All(start, end, startCode, endUTF8.ByteAt(upto) - 1, endUTF8.len - upto - 1);
            }

            int n = utf8.CreateState();
            utf8.AddTransition(start, n, endUTF8.ByteAt(upto));
            End(n, end, endUTF8, 1 + upto, true);
        }
    }

    private void All(int start, int end, int startCode, int endCode, int left)
    {
        if (left == 0)
        {
            utf8.AddTransition(start, end, startCode, endCode);
        }
        else
        {
            int lastN = utf8.CreateState();
            utf8.AddTransition(start, lastN, startCode, endCode);
            while (left > 1)
            {
                int n = utf8.CreateState();
                // type=all*
                utf8.AddTransition(lastN, n, 128, 191);
                left--;
                lastN = n;
            }

            // type = all*
            utf8.AddTransition(lastN, end, 128, 191);
        }
    }

    internal Automaton.Builder utf8;
    /// <summary>
    /// Converts an incoming utf32 automaton to an equivalent utf8 one. The incoming automaton need not
    /// be deterministic. Note that the returned automaton will not in general be deterministic, so you
    /// must determinize it if that's needed.
    /// </summary>
    public Lucene.Util.Automaton.Automaton Convert(Lucene.Util.Automaton.Automaton utf32)
    {
        if (utf32.GetNumStates() == 0)
        {
            return utf32;
        }

        int[] map = new int[utf32.GetNumStates()];
        DummyArrays.Fill(map, -1);
        IntArrayList pending = new IntArrayList();
        int utf32State = 0;
        pending.Add(utf32State);
        utf8 = new Automaton.Builder();
        int utf8State = utf8.CreateState();
        utf8.SetAccept(utf8State, utf32.IsAccept(utf32State));
        map[utf32State] = utf8State;
        Transition scratch = new Transition();
        while (pending.Count() != 0)
        {
            utf32State = pending.RemoveLast();
            utf8State = map[utf32State];
            if (Asserts.Enabled && !(utf8State != -1))
                throw new InvalidOperationException("utf8State!=-1");
            int numTransitions = utf32.GetNumTransitions(utf32State);
            utf32.InitTransition(utf32State, scratch);
            for (int i = 0; i < numTransitions; i++)
            {
                utf32.GetNextTransition(scratch);
                int destUTF32 = scratch.dest;
                int destUTF8 = map[destUTF32];
                if (destUTF8 == -1)
                {
                    destUTF8 = utf8.CreateState();
                    utf8.SetAccept(destUTF8, utf32.IsAccept(destUTF32));
                    map[destUTF32] = destUTF8;
                    pending.Add(destUTF32);
                }

                // Writes new transitions into pendingTransitions:
                ConvertOneEdge(utf8State, destUTF8, scratch.min, scratch.max);
            }
        }

        return utf8.Finish();
    }
}
