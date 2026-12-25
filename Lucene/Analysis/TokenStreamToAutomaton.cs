using Lucene.Analysis.TokenAttributes;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Analysis;

/// <summary>
/// Consumes a TokenStream and creates an <see cref="Automaton"/> where the transition labels are UTF8
/// bytes (or Unicode code points if unicodeArcs is true) from the <see cref="ITermToBytesRefAttribute"/>.
/// Between tokens we insert POS_SEP and for holes we insert HOLE.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class TokenStreamToAutomaton
{
    private bool preservePositionIncrements;
    private bool finalOffsetGapAsHole;
    private bool unicodeArcs;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public TokenStreamToAutomaton()
    {
        this.preservePositionIncrements = true;
    }

    /// <summary>
    /// Whether to generate holes in the automaton for missing positions, <c>true</c> by default.
    /// </summary>
    public virtual void SetPreservePositionIncrements(bool enablePositionIncrements)
    {
        this.preservePositionIncrements = enablePositionIncrements;
    }

    /// <summary>
    /// If true, any final offset gaps will result in adding a position hole.
    /// </summary>
    public virtual void SetFinalOffsetGapAsHole(bool finalOffsetGapAsHole)
    {
        this.finalOffsetGapAsHole = finalOffsetGapAsHole;
    }

    /// <summary>
    /// Whether to make transition labels Unicode code points instead of UTF8 bytes, <c>false</c>
    /// by default
    /// </summary>
    public virtual void SetUnicodeArcs(bool unicodeArcs)
    {
        this.unicodeArcs = unicodeArcs;
    }

    private class Position : RollingBuffer.IResettable
    {
        // Any tokens that ended at our position arrive to this state:
        internal int arriving = -1;
        // Any tokens that start at our position leave from this state:
        internal int leaving = -1;
        public virtual void Reset()
        {
            arriving = -1;
            leaving = -1;
        }
    }

    private class Positions : RollingBuffer<Position>
    {
        public Positions() : base(() => new Position())
        {
        }
    }

    /// <summary>
    /// Subclass and implement this if you need to change the token (such as escaping certain bytes)
    /// before it's turned into a graph.
    /// </summary>
    protected virtual BytesRef ChangeToken(BytesRef @in)
    {
        return @in;
    }

    /// <summary>
    /// We create transition between two adjacent tokens.
    /// </summary>
    public static readonly byte POS_SEP = 0x001f;
    /// <summary>
    /// We add this arc to represent a hole.
    /// </summary>
    public static readonly int HOLE = 0x001e;
    /// <summary>
    /// Pulls the graph (including <see cref="IPositionLengthAttribute"/>) from the provided <see cref="TokenStream"/>, and creates the corresponding automaton where arcs are bytes (or Unicode code
    /// points if unicodeArcs = true) from each term.
    /// </summary>
    public virtual Automaton ToAutomaton(TokenStream @in)
    {
        Automaton.Builder builder = new Automaton.Builder();
        builder.CreateState();
        ITermToBytesRefAttribute termBytesAtt = @in.AddAttribute<ITermToBytesRefAttribute>(typeof(ITermToBytesRefAttribute));
        IPositionIncrementAttribute posIncAtt = @in.AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        IPositionLengthAttribute posLengthAtt = @in.AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute));
        IOffsetAttribute offsetAtt = @in.AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        @in.Reset();
        RollingBuffer<Position> positions = new Positions();
        int pos = -1;
        int freedPos = 0;
        Position posData = null;
        int maxOffset = 0;
        while (@in.IncrementToken())
        {
            int posInc = posIncAtt.GetPositionIncrement();
            if (preservePositionIncrements == false && posInc > 1)
            {
                posInc = 1;
            }

            if (Asserts.Enabled && !(pos > -1 || posInc > 0))
                throw new InvalidOperationException("pos>-1||posInc>0");
            if (posInc > 0)
            {
                // New node:
                pos += posInc;
                posData = positions[pos];
                if (Asserts.Enabled && !(posData.leaving == -1))
                    throw new InvalidOperationException("posData.leaving==-1");
                if (posData.arriving == -1)
                {
                    // No token ever arrived to this position
                    if (pos == 0)
                    {
                        // OK: this is the first token
                        posData.leaving = 0;
                    }
                    else
                    {
                        // This means there's a hole (eg, StopFilter
                        // does this):
                        posData.leaving = builder.CreateState();
                        AddHoles(builder, positions, pos);
                    }
                }
                else
                {
                    posData.leaving = builder.CreateState();
                    builder.AddTransition(posData.arriving, posData.leaving, POS_SEP);
                    if (posInc > 1)
                    {
                        // A token spanned over a hole; add holes
                        // "under" it:
                        AddHoles(builder, positions, pos);
                    }
                }

                while (freedPos <= pos)
                {
                    Position freePosData = positions[freedPos];
                    // don't free this position yet if we may still need to fill holes over it:
                    if (freePosData.arriving == -1 || freePosData.leaving == -1)
                    {
                        break;
                    }

                    positions.FreeBefore(freedPos);
                    freedPos++;
                }
            }

            int endPos = pos + posLengthAtt.GetPositionLength();
            BytesRef termUTF8 = ChangeToken(termBytesAtt.GetBytesRef());
            int[] termUnicode = null;
            Position endPosData = positions[endPos];
            if (endPosData.arriving == -1)
            {
                endPosData.arriving = builder.CreateState();
            }

            int termLen;
            if (unicodeArcs)
            {
                string utf16 = termUTF8.Utf8ToString();
                termUnicode = new int[utf16.CodePointCount(0, utf16.Length)];
                termLen = termUnicode.Length;
                for (int cp, i = 0, j = 0; i < utf16.Length; i += Character.CharCount(cp))
                {
                    termUnicode[j++] = cp = utf16.CodePointAt(i);
                }
            }
            else
            {
                termLen = termUTF8.length;
            }

            int state = posData.leaving;
            for (int byteIDX = 0; byteIDX < termLen; byteIDX++)
            {
                int nextState = byteIDX == termLen - 1 ? endPosData.arriving : builder.CreateState();
                int c;
                if (unicodeArcs)
                {
                    c = termUnicode[byteIDX];
                }
                else
                {
                    c = termUTF8.bytes[termUTF8.offset + byteIDX] & 0xff;
                }

                builder.AddTransition(state, nextState, c);
                state = nextState;
            }

            maxOffset = Math.Max(maxOffset, offsetAtt.EndOffset());
        }

        @in.End();
        int endPosInc = posIncAtt.GetPositionIncrement();
        if (endPosInc == 0 && finalOffsetGapAsHole && offsetAtt.EndOffset() > maxOffset)
        {
            endPosInc = 1;
        }
        else if (endPosInc > 0 && preservePositionIncrements == false)
        {
            endPosInc = 0;
        }

        int endState;
        if (endPosInc > 0)
        {
            // there were hole(s) after the last token
            endState = builder.CreateState();
            // add trailing holes now:
            int lastState = endState;
            while (true)
            {
                int state1 = builder.CreateState();
                builder.AddTransition(lastState, state1, HOLE);
                endPosInc--;
                if (endPosInc == 0)
                {
                    builder.SetAccept(state1, true);
                    break;
                }

                int state2 = builder.CreateState();
                builder.AddTransition(state1, state2, POS_SEP);
                lastState = state2;
            }
        }
        else
        {
            endState = -1;
        }

        pos++;
        while (pos <= positions.GetMaxPos())
        {
            posData = positions[pos];
            if (posData.arriving != -1)
            {
                if (endState != -1)
                {
                    builder.AddTransition(posData.arriving, endState, POS_SEP);
                }
                else
                {
                    builder.SetAccept(posData.arriving, true);
                }
            }

            pos++;
        }

        return builder.Finish();
    }

    private static void AddHoles(Automaton.Builder builder, RollingBuffer<Position> positions, int pos)
    {
        Position posData = positions[pos];
        Position prevPosData = positions[pos - 1];
        while (posData.arriving == -1 || prevPosData.leaving == -1)
        {
            if (posData.arriving == -1)
            {
                posData.arriving = builder.CreateState();
                builder.AddTransition(posData.arriving, posData.leaving, POS_SEP);
            }

            if (prevPosData.leaving == -1)
            {
                if (pos == 1)
                {
                    prevPosData.leaving = 0;
                }
                else
                {
                    prevPosData.leaving = builder.CreateState();
                }

                if (prevPosData.arriving != -1)
                {
                    builder.AddTransition(prevPosData.arriving, prevPosData.leaving, POS_SEP);
                }
            }

            builder.AddTransition(prevPosData.leaving, posData.arriving, HOLE);
            pos--;
            if (pos <= 0)
            {
                break;
            }

            posData = prevPosData;
            prevPosData = positions[pos - 1];
        }
    }
}
