using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Util;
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
using static Lucene.Tests.Analysis.LookaheadTokenFilter;

namespace Lucene.Tests.Analysis;
public abstract partial class LookaheadTokenFilter<T> : TokenFilter
    where T : LookaheadTokenFilter.Position
{
    private static readonly bool DEBUG = false;
    protected readonly PositionIncrementAttribute posIncAtt;
    protected readonly PositionLengthAttribute posLenAtt;
    protected readonly OffsetAttribute offsetAtt;
    // Position of last read input token:
    protected int inputPos;
    // Position of next possible output token to return:
    protected int outputPos;
    // True if we hit end from our input:
    protected bool end;
    private bool tokenPending;
    private bool insertPending;
}
public abstract partial class LookaheadTokenFilter
{
    /// <summary>
    /// Holds all state for a single position; subclass this to record other state at each position.
    /// </summary>
    public class Position : RollingBuffer.Resettable
    {
        // Buffered input tokens at this position:
        public readonly IList<AttributeSource.State> inputTokens = new List<AttributeSource.State>();
        // Next buffered token to be returned to consumer:
        public int nextRead;
        // Any token leaving from this position should have this startOffset:
        public int startOffset = -1;
        // Any token arriving to this position should have this endOffset:
        public int endOffset = -1;
        public virtual void Reset()
        {
            inputTokens.Clear();
            nextRead = 0;
            startOffset = -1;
            endOffset = -1;
        }

        public virtual void Add(AttributeSource.State state)
        {
            inputTokens.Add(state);
        }

        public virtual AttributeSource.State NextState()
        {
            if (!(nextRead < inputTokens.Count))
                throw new InvalidOperationException("nextRead<inputTokens.Count");
            return inputTokens[nextRead++];
        }
    }
}
public abstract partial class LookaheadTokenFilter<T> : TokenFilter
    where T : LookaheadTokenFilter.Position
{
    protected LookaheadTokenFilter(TokenStream input) : base(input)
    {
        posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        posLenAtt = AddAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        positions = new AnonymousRollingBuffer(this);
    }

    /// <summary>
    /// Call this only from within afterPosition, to insert a new token. After calling this you should
    /// set any necessary token you need.
    /// </summary>
    protected virtual void InsertToken()
    {
        if (tokenPending)
        {
            positions[inputPos].Add(CaptureState());
            tokenPending = false;
        }

        if (!(!insertPending))
            throw new InvalidOperationException("!insertPending");
        insertPending = true;
    }

    /// <summary>
    /// This is called when all input tokens leaving a given position have been returned. Override this
    /// and call insertToken and then set whichever token's attributes you want, if you want to inject
    /// a token starting from this position.
    /// </summary>
    protected virtual void AfterPosition()
    {
    }

    protected abstract T NewPosition();
    protected readonly RollingBuffer<T> positions = new AnonymousRollingBuffer(this);
    private sealed class AnonymousRollingBuffer : RollingBuffer
    {
        protected T NewInstance()
        {
            return this.pclass.NewPosition();
        }

        private readonly LookaheadTokenFilter<T> pclass;
        public AnonymousRollingBuffer(LookaheadTokenFilter<T> pclass):base(pclass.NewPosition)
        {
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// Returns true if there is a new token.
    /// </summary>
    protected virtual bool PeekToken()
    {
        if (DEBUG)
        {
            DummySystem.@out.Println("LTF.peekToken inputPos=" + inputPos + " outputPos=" + outputPos + " tokenPending=" + tokenPending);
        }

        if (!(!end))
            throw new InvalidOperationException("!end");
        if (!(inputPos == -1 || outputPos <= inputPos))
            throw new InvalidOperationException("inputPos==-1||outputPos<=inputPos");
        if (tokenPending)
        {
            positions[inputPos].Add(CaptureState());
            tokenPending = false;
        }

        bool gotToken = input.IncrementToken();
        if (DEBUG)
        {
            DummySystem.@out.Println("  input.incrToken() returned " + gotToken);
        }

        if (gotToken)
        {
            inputPos += posIncAtt.GetPositionIncrement();
            if (!(inputPos >= 0))
                throw new InvalidOperationException("inputPos>=0");
            if (DEBUG)
            {
                DummySystem.@out.Println("  now inputPos=" + inputPos);
            }

            Position startPosData = positions[inputPos];
            Position endPosData = positions[inputPos + posLenAtt.GetPositionLength()];
            int startOffset = offsetAtt.StartOffset();
            if (startPosData.startOffset == -1)
            {
                startPosData.startOffset = startOffset;
            }
            else
            {
                // Make sure our input isn't messing up offsets:
                if (!(startPosData.startOffset == startOffset))
                    throw new InvalidOperationException("prev startOffset=" + startPosData.startOffset + " vs new startOffset=" + startOffset + " inputPos=" + inputPos);
            }

            int endOffset = offsetAtt.EndOffset();
            if (endPosData.endOffset == -1)
            {
                endPosData.endOffset = endOffset;
            }
            else
            {
                // Make sure our input isn't messing up offsets:
                if (!(endPosData.endOffset == endOffset))
                    throw new InvalidOperationException("prev endOffset=" + endPosData.endOffset + " vs new endOffset=" + endOffset + " inputPos=" + inputPos);
            }

            tokenPending = true;
        }
        else
        {
            end = true;
        }

        return gotToken;
    }

    /// <summary>
    /// Call this when you are done looking ahead; it will set the next token to return. Return the
    /// boolean back to the caller.
    /// </summary>
    protected virtual bool NextToken()
    {
        // System.out.println("  nextToken: tokenPending=" + tokenPending);
        if (DEBUG)
        {
            DummySystem.@out.Println("LTF.nextToken inputPos=" + inputPos + " outputPos=" + outputPos + " tokenPending=" + tokenPending);
        }

        Position posData = positions[outputPos];
        // While loop here in case we have to
        // skip over a hole from the input:
        while (true)
        {
            // System.out.println("    check buffer @ outputPos=" +
            // outputPos + " inputPos=" + inputPos + " nextRead=" +
            // posData.nextRead + " vs size=" +
            // posData.inputTokens.size());
            // See if we have a previously buffered token to
            // return at the current position:
            if (posData.nextRead < posData.inputTokens.Count)
            {
                if (DEBUG)
                {
                    DummySystem.@out.Println("  return previously buffered token");
                }

                // This position has buffered tokens to serve up:
                if (tokenPending)
                {
                    positions[inputPos].Add(CaptureState());
                    tokenPending = false;
                }

                RestoreState(positions[outputPos].NextState());
                // System.out.println("      return!");
                return true;
            }

            if (inputPos == -1 || outputPos == inputPos)
            {
                // No more buffered tokens:
                // We may still get input tokens at this position
                // System.out.println("    break buffer");
                if (tokenPending)
                {
                    // Fast path: just return token we had just incr'd,
                    // without having captured/restored its state:
                    if (DEBUG)
                    {
                        DummySystem.@out.Println("  pass-through: return pending token");
                    }

                    tokenPending = false;
                    return true;
                }
                else if (end || !PeekToken())
                {
                    if (DEBUG)
                    {
                        DummySystem.@out.Println("  END");
                    }

                    AfterPosition();
                    if (insertPending)
                    {
                        // Subclass inserted a token at this same
                        // position:
                        if (DEBUG)
                        {
                            DummySystem.@out.Println("  return inserted token");
                        }

                        if (!(InsertedTokenConsistent()))
                            throw new InvalidOperationException("InsertedTokenConsistent()");
                        insertPending = false;
                        return true;
                    }

                    return false;
                }
            }
            else
            {
                if (posData.startOffset != -1)
                {
                    // This position had at least one token leaving
                    if (DEBUG)
                    {
                        DummySystem.@out.Println("  call afterPosition");
                    }

                    AfterPosition();
                    if (insertPending)
                    {
                        // Subclass inserted a token at this same
                        // position:
                        if (DEBUG)
                        {
                            DummySystem.@out.Println("  return inserted token");
                        }

                        if (!(InsertedTokenConsistent()))
                            throw new InvalidOperationException("InsertedTokenConsistent()");
                        insertPending = false;
                        return true;
                    }
                }

                // Done with this position; move on:
                outputPos++;
                if (DEBUG)
                {
                    DummySystem.@out.Println("  next position: outputPos=" + outputPos);
                }

                positions.FreeBefore(outputPos);
                posData = positions[outputPos];
            }
        }
    }

    // If subclass inserted a token, make sure it had in fact
    // looked ahead enough:
    private bool InsertedTokenConsistent()
    {
        int posLen = posLenAtt.GetPositionLength();
        Position endPosData = positions[outputPos + posLen];
        if (!(endPosData.endOffset != -1))
            throw new InvalidOperationException("endPosData.endOffset!=-1");
        if (!(offsetAtt.EndOffset() == endPosData.endOffset))
            throw new InvalidOperationException("offsetAtt.endOffset=" + offsetAtt.EndOffset() + " vs expected=" + endPosData.endOffset);
        return true;
    }

    public override void Reset()
    {
        base.Reset();
        positions.Reset();
        inputPos = -1;
        outputPos = 0;
        tokenPending = false;
        end = false;
    }
}