using Lucene.Analysis;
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

namespace Lucene.Analysis.Sinks;
public sealed class TeeSinkTokenFilter : TokenFilter
{
    private readonly States cachedStates = new States();
    public TeeSinkTokenFilter(TokenStream input) : base(input)
    {
    }

    /// <summary>
    /// Returns a new {@link SinkTokenStream} that receives all tokens consumed by this stream.
    /// </summary>
    public TokenStream NewSinkTokenStream()
    {
        return new SinkTokenStream(this.CloneAttributes(), cachedStates);
    }

    /// <summary>
    /// <code>TeeSinkTokenFilter</code> passes all tokens to the added sinks when itself is consumed.
    /// To be sure that all tokens from the input stream are passed to the sinks, you can call this
    /// methods. This instance is exhausted after this method returns, but all sinks are instant
    /// available.
    /// </summary>
    public void ConsumeAllTokens()
    {
        while (IncrementToken())
        {
        }
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            cachedStates.Add(CaptureState());
            return true;
        }

        return false;
    }

    public override void End()
    {
        base.End();
        cachedStates.SetFinalState(CaptureState());
    }

    public override void Reset()
    {
        cachedStates.Reset();
        base.Reset();
    }

    /// <summary>
    /// TokenStream output from a tee.
    /// </summary>
    public sealed class SinkTokenStream : TokenStream
    {
        private readonly States cachedStates;
        private IEnumerator<AttributeSource.State> it = null;
        public SinkTokenStream(AttributeSource source, States cachedStates) : base(source)
        {
            this.cachedStates = cachedStates;
        }

        public override bool IncrementToken()
        {
            if (!it.MoveNext())
            {
                return false;
            }

            AttributeSource.State state = it.Current;
            RestoreState(state);
            return true;
        }

        public override void End()
        {
            State finalState = cachedStates.GetFinalState();
            if (finalState != null)
            {
                RestoreState(finalState);
            }
        }

        public override void Reset()
        {
            it = cachedStates.GetStates();
        }
    }

    /// <summary>
    /// A convenience wrapper for storing the cached states as well the final state of the stream.
    /// </summary>
    public sealed class States
    {
        private readonly IList<State> states = new List<State>();
        private State finalState;
        public States()
        {
        }

        internal void SetFinalState(State finalState)
        {
            this.finalState = finalState;
        }

        internal State GetFinalState()
        {
            return finalState;
        }

        internal void Add(State state)
        {
            states.Add(state);
        }

        internal IEnumerator<State> GetStates()
        {
            return states.GetEnumerator();
        }

        internal void Reset()
        {
            finalState = null;
            states.Clear();
        }
    }
}