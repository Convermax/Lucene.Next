using Lucene.Analysis;
using Lucene.Analysis.Util;
using Lucene.Internal.Hppc;
using Lucene.Util;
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

namespace Lucene.Analysis.Charfilter;
public class MappingCharFilter : BaseCharFilter
{
    private readonly Outputs<CharsRef> outputs = CharSequenceOutputs.GetSingleton();
    private readonly FST<CharsRef> map;
    private readonly FST.BytesReader fstReader;
    private readonly RollingCharBuffer buffer = new RollingCharBuffer();
    private readonly FST.Arc<CharsRef> scratchArc = new FST.Arc<CharsRef>();
    private readonly CharObjectHashMap<FST.Arc<CharsRef>> cachedRootArcs;
    private CharsRef replacement;
    private int replacementPointer;
    private int inputOff;
    /// <summary>
    /// Default constructor that takes a {@link Reader}.
    /// </summary>
    public MappingCharFilter(NormalizeCharMap normMap, System.IO.TextReader @in) : base(@in)
    {
        buffer.Reset(@in);
        map = normMap.map;
        cachedRootArcs = normMap.cachedRootArcs;
        if (map != null)
        {
            fstReader = map.GetBytesReader();
        }
        else
        {
            fstReader = null;
        }
    }

    //This method intentionally left there to cause compilation warns/error in case we actually using it in some place we dont aware of
    public virtual void Reset()
    {
        throw new NotImplementedException("There is no resetting in net framework and does not seems like we using it anywhere");
        //input.Reset();
        //buffer.Reset(input);
        //replacement = null;
        //inputOff = 0;
    }

    public override int Read()
    {
        // System.out.println("\nread");
        while (true)
        {
            if (replacement != null && replacementPointer < replacement.length)
            {
                // System.out.println("  return repl[" + replacementPointer + "]=" +
                // replacement.chars[replacement.offset + replacementPointer]);
                return replacement.chars[replacement.offset + replacementPointer++];
            }

            int lastMatchLen = -1;
            CharsRef lastMatch = null;
            int firstCH = buffer[inputOff];
            if (firstCH != -1)
            {
                FST.Arc<CharsRef>? arc = (FST.Arc<CharsRef>?)cachedRootArcs[(char)(firstCH)];
                if (arc != null)
                {
                    if (!FST.TargetHasArcs(arc))
                    {
                        // Fast pass for single character match:
                        if (!(arc.IsFinal()))
                            throw new InvalidOperationException("arc.IsFinal()");
                        lastMatchLen = 1;
                        lastMatch = arc.Output();
                    }
                    else
                    {
                        int lookahead = 0;
                        CharsRef output = arc.Output();
                        while (true)
                        {
                            lookahead++;
                            if (arc.IsFinal())
                            {
                                // Match! (to node is final)
                                lastMatchLen = lookahead;
                                lastMatch = outputs.Add(output, arc.NextFinalOutput()); // Greedy: keep searching to see if there's a
                            // longer match...
                            }

                            if (!FST.TargetHasArcs(arc))
                            {
                                break;
                            }

                            int ch = buffer[inputOff + lookahead];
                            if (ch == -1)
                            {
                                break;
                            }

                            if ((arc = map.FindTargetArc(ch, arc, scratchArc, fstReader)) == null)
                            {
                                // Dead end
                                break;
                            }

                            output = outputs.Add(output, arc.Output());
                        }
                    }
                }
            }

            if (lastMatch != null)
            {
                inputOff += lastMatchLen;
                int diff = lastMatchLen - lastMatch.length;
                if (diff != 0)
                {
                    int prevCumulativeDiff = GetLastCumulativeDiff();
                    if (diff > 0)
                    {
                        // Replacement is shorter than matched input:
                        AddOffCorrectMap(inputOff - diff - prevCumulativeDiff, prevCumulativeDiff + diff);
                    }
                    else
                    {
                        // Replacement is longer than matched input: remap
                        // the "extra" chars all back to the same input
                        // offset:
                        int outputStart = inputOff - prevCumulativeDiff;
                        for (int extraIDX = 0; extraIDX < -diff; extraIDX++)
                        {
                            AddOffCorrectMap(outputStart + extraIDX, prevCumulativeDiff - extraIDX - 1);
                        }
                    }
                }

                replacement = lastMatch;
                replacementPointer = 0;
            }
            else
            {
                int ret = buffer[inputOff];
                if (ret != -1)
                {
                    inputOff++;
                    buffer.FreeBefore(inputOff);
                }

                return ret;
            }
        }
    }

    public override int Read(char[] cbuf, int off, int len)
    {
        int numRead = 0;
        for (int i = off; i < off + len; i++)
        {
            int c = Read();
            if (c == -1)
                break;
            cbuf[i] = (char)(c);
            numRead++;
        }

        return numRead == 0 ? -1 : numRead;
    }
}