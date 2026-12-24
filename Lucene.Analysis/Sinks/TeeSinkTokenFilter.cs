using Lucene.Util;

namespace Lucene.Analysis.Sinks;

/// <summary>
/// <para>
/// This TokenFilter provides the ability to set aside attribute states that have already been
/// analyzed. This is useful in situations where multiple fields share many common analysis steps and
/// then go their separate ways.
/// </para>
/// <para>
/// It is also useful for doing things like entity extraction or proper noun analysis as part of
/// the analysis workflow and saving off those tokens for use in another field.
/// </para>
/// <code>
/// TeeSinkTokenFilter source1 = new TeeSinkTokenFilter(new WhitespaceTokenizer());
/// TeeSinkTokenFilter.SinkTokenStream sink1 = source1.newSinkTokenStream();
/// TeeSinkTokenFilter.SinkTokenStream sink2 = source1.newSinkTokenStream();
///
/// TokenStream final1 = new LowerCaseFilter(source1);
/// TokenStream final2 = new EntityDetect(sink1);
/// TokenStream final3 = new URLDetect(sink2);
///
/// d.add(new TextField("f1", final1));
/// d.add(new TextField("f2", final2));
/// d.add(new TextField("f3", final3));
/// </code>
/// <para>
/// In this example, <c>sink1</c> and <c>sink2</c> will both get tokens from <c>source1</c>
/// after whitespace tokenization, and will further do additional token filtering, e.g. detect
/// entities and URLs.
/// </para>
/// <para>
/// <b>NOTE</b>: it is important, that tees are consumed before sinks, therefore you should add
/// them to the document before the sinks. In the above example, <i>f1</i> is added before the other
/// fields, and so by the time they are processed, it has already been consumed, which is the correct
/// way to index the three streams. If for some reason you cannot ensure that, you should call <c>ConsumeAllTokens()</c> before adding the sinks to document fields.
/// </para>
/// </summary>
public sealed class TeeSinkTokenFilter : TokenFilter
{
    private readonly States cachedStates = new States();
    public TeeSinkTokenFilter(TokenStream input) : base(input)
    {
    }

    /// <summary>
    /// Returns a new <see cref="SinkTokenStream"/> that receives all tokens consumed by this stream.
    /// </summary>
    public TokenStream NewSinkTokenStream()
    {
        return new SinkTokenStream(this.CloneAttributes(), cachedStates);
    }

    /// <summary>
    /// <c>TeeSinkTokenFilter</c> passes all tokens to the added sinks when itself is consumed.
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
        internal SinkTokenStream(AttributeSource source, States cachedStates) : base(source)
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
    internal sealed class States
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
