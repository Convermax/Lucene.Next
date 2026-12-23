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

namespace Lucene.Analysis.Miscellaneous;
public abstract class ConditionalTokenFilter : TokenFilter
{
    private enum TokenState
    {
        READING,
        PREBUFFERING,
        DELEGATING
    }

    private sealed class OneTimeWrapper : TokenStream
    {
        private readonly OffsetAttribute offsetAtt;
        private readonly PositionIncrementAttribute posIncAtt;
        public OneTimeWrapper(AttributeSource attributeSource, ConditionalTokenFilter pclass) : base(attributeSource)
        {
            this.pclass = pclass;
            this.offsetAtt = attributeSource.AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
            this.posIncAtt = attributeSource.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        }

        public override bool IncrementToken()
        {
            if (this.pclass.state == TokenState.PREBUFFERING)
            {
                if (posIncAtt.GetPositionIncrement() == 0)
                {
                    this.pclass.adjustPosition = true;
                    posIncAtt.SetPositionIncrement(1);
                }

                this.pclass.state = TokenState.DELEGATING;
                return true;
            }

            if (Asserts.Enabled && !(this.pclass.state == TokenState.DELEGATING))
                throw new InvalidOperationException("state==TokenState.DELEGATING");
            if (this.pclass.input.IncrementToken())
            {
                if (this.pclass.ShouldFilter())
                {
                    return true;
                }

                this.pclass.endOffset = offsetAtt.EndOffset();
                this.pclass.bufferedState = CaptureState();
            }
            else
            {
                this.pclass.exhausted = true;
            }

            return false;
        }

        public override void Reset()
        {
        }

        public override void End()
        {
            // imitate Tokenizer.end() call - endAttributes, set final offset
            if (this.pclass.exhausted)
            {
                if (this.pclass.endState == null)
                {
                    this.pclass.input.End();
                    this.pclass.endState = CaptureState();
                }

                this.pclass.endOffset = offsetAtt.EndOffset();
            }

            EndAttributes();
            offsetAtt.SetOffset(this.pclass.endOffset, this.pclass.endOffset);
        }

        private readonly ConditionalTokenFilter pclass;
    }

    private readonly TokenStream @delegate;
    private TokenState state = TokenState.READING;
    private bool lastTokenFiltered;
    private State bufferedState = null;
    private bool exhausted;
    private bool adjustPosition;
    private State endState = null;
    private int endOffset;
    private readonly PositionIncrementAttribute posIncAtt;
    /// <summary>
    /// Create a new ConditionalTokenFilter
    /// </summary>
    /// <param name = "input">the input TokenStream</param>
    /// <param name = "inputFactory">a factory function to create the wrapped filter(s)</param>
    protected ConditionalTokenFilter(TokenStream input, Func<TokenStream, TokenStream> inputFactory) : base(input)
    {
        posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        this.@delegate = inputFactory.Apply(new OneTimeWrapper(this.input, this));
    }

    /// <summary>
    /// Whether or not to execute the wrapped TokenFilter(s) for the current token
    /// </summary>
    protected abstract bool ShouldFilter();
    public override void Reset()
    {
        base.Reset();
        this.@delegate.Reset();
        this.state = TokenState.READING;
        this.lastTokenFiltered = false;
        this.bufferedState = null;
        this.exhausted = false;
        this.adjustPosition = false;
        this.endOffset = -1;
        this.endState = null;
    }

    public override void End()
    {
        if (endState == null)
        {
            base.End();
            endState = CaptureState();
        }
        else
        {
            RestoreState(endState);
        }

        endOffset = GetAttribute<OffsetAttribute>(typeof(OffsetAttribute)).EndOffset();
        if (lastTokenFiltered)
        {
            this.@delegate.End();
            endState = CaptureState();
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        this.@delegate.Dispose();
    }

    public override bool IncrementToken()
    {
        lastTokenFiltered = false;
        while (true)
        {
            if (state == TokenState.READING)
            {
                if (bufferedState != null)
                {
                    RestoreState(bufferedState);
                    bufferedState = null;
                    lastTokenFiltered = false;
                    return true;
                }

                if (exhausted == true)
                {
                    return false;
                }

                if (input.IncrementToken() == false)
                {
                    exhausted = true;
                    return false;
                }

                if (ShouldFilter())
                {
                    lastTokenFiltered = true;
                    state = TokenState.PREBUFFERING;
                    // we determine that the delegate has emitted all the tokens it can at the current
                    // position when OneTimeWrapper.incrementToken() is called in DELEGATING state.  To
                    // signal this back to the delegate, we return false, so we now need to reset it
                    // to ensure that it can continue to emit more tokens
                    @delegate.Reset();
                    bool more = @delegate.IncrementToken();
                    if (more)
                    {
                        state = TokenState.DELEGATING;
                        if (adjustPosition)
                        {
                            int posInc = posIncAtt.GetPositionIncrement();
                            posIncAtt.SetPositionIncrement(posInc - 1);
                        }

                        adjustPosition = false;
                    }
                    else
                    {
                        state = TokenState.READING;
                        return EndDelegating();
                    }

                    return true;
                }

                return true;
            }

            if (state == TokenState.DELEGATING)
            {
                lastTokenFiltered = true;
                if (@delegate.IncrementToken())
                {
                    return true;
                }

                // no more cached tokens
                state = TokenState.READING;
                return EndDelegating();
            }
        }
    }

    private bool EndDelegating()
    {
        if (bufferedState == null)
        {
            if (Asserts.Enabled && !(exhausted == true))
                throw new InvalidOperationException("exhausted==true");
            return false;
        }

        @delegate.End();
        int posInc = posIncAtt.GetPositionIncrement();
        RestoreState(bufferedState);
        // System.out.println("Buffered posInc: " + posIncAtt.getPositionIncrement() + "   Delegated
        // posInc: " + posInc);
        posIncAtt.SetPositionIncrement(posIncAtt.GetPositionIncrement() + posInc);
        if (adjustPosition)
        {
            posIncAtt.SetPositionIncrement(posIncAtt.GetPositionIncrement() - 1);
            adjustPosition = false;
        }

        bufferedState = null;
        return true;
    }
}