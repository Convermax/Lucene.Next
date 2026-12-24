using System.Text;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Concatenates/Joins every incoming token with a separator into one output token for every path
/// through the token stream (which is a graph). In simple cases this yields one token, but in the
/// presence of any tokens with a zero positionIncrement (e.g. synonyms) it will be more. This filter
/// uses the token bytes, position increment, and position length of the incoming stream. Other
/// attributes are not used or manipulated.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class ConcatenateGraphFilter : TokenStream
{
    /*
     * Token stream which converts a provided token stream to an automaton.
     * The accepted strings enumeration from the automaton are available through the
     * {@link org.apache.lucene.analysis.tokenattributes.TermToBytesRefAttribute} attribute
     * The token stream uses a {@link org.apache.lucene.analysis.tokenattributes.PayloadAttribute} to store
     * a completion's payload (see {@link ConcatenateGraphFilter#setPayload(org.apache.lucene.util.BytesRef)})
     */
    /// <summary>
    /// Represents the default separator between tokens.
    /// </summary>
    public static readonly int SEP_LABEL = TokenStreamToAutomaton.POS_SEP;
    public static readonly int DEFAULT_MAX_GRAPH_EXPANSIONS = Operations.DEFAULT_DETERMINIZE_WORK_LIMIT;
    public static readonly Rune DEFAULT_TOKEN_SEPARATOR = new Rune(SEP_LABEL);
    public static readonly bool DEFAULT_PRESERVE_SEP = true;
    public static readonly bool DEFAULT_PRESERVE_POSITION_INCREMENTS = true;
    private readonly BytesRefBuilderTermAttribute bytesAtt;
    private readonly PositionIncrementAttribute posIncrAtt;
    private readonly OffsetAttribute offsetAtt;
    private readonly TokenStream inputTokenStream;
    private readonly Rune? tokenSeparator;
    private readonly bool preservePositionIncrements;
    private readonly int maxGraphExpansions;
    private LimitedFiniteStringsIterator finiteStrings;
    private CharTermAttribute charTermAttribute;
    private bool wasReset = false;
    private int endOffset;
    /// <summary>
    /// <para>
    /// Creates a token stream to convert <c>input</c> to a token stream of accepted strings by
    /// its token stream graph.
    /// </para>
    /// <para>
    /// This constructor uses the default settings of the constants in this class.
    /// </para>
    /// </summary>
    public ConcatenateGraphFilter(TokenStream inputTokenStream) : this(inputTokenStream, DEFAULT_TOKEN_SEPARATOR, DEFAULT_PRESERVE_POSITION_INCREMENTS, DEFAULT_MAX_GRAPH_EXPANSIONS)
    {
    }

    /// <summary>
    /// Creates a token stream to convert <c>input</c> to a token stream of accepted strings by
    /// its token stream graph.
    /// </summary>
    /// <param name="inputTokenStream">The input/incoming TokenStream</param>
    /// <param name="tokenSeparator">Separator to use for concatenation. Can be null, in this case tokens will
    ///     be concatenated without any separators.</param>
    /// <param name="preservePositionIncrements">Whether to add an empty token for missing positions. The
    ///     effect is a consecutive <see cref="SEP_LABEL"/>. When false, it's as if there were no missing
    ///     positions (we pretend the surrounding tokens were adjacent).</param>
    /// <param name="maxGraphExpansions">If the tokenStream graph has more than this many possible paths
    ///     through, then we'll throw <see cref="TooComplexToDeterminizeException"/> to preserve the
    ///     stability and memory of the machine.</param>
    /// <exception cref="TooComplexToDeterminizeException">if the tokenStream graph has more than <c>maxGraphExpansions</c> expansions</exception>
    public ConcatenateGraphFilter(TokenStream inputTokenStream, Rune? tokenSeparator, bool preservePositionIncrements, int maxGraphExpansions)
    {
        bytesAtt = AddAttribute<BytesRefBuilderTermAttribute>(typeof(BytesRefBuilderTermAttribute));
        posIncrAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        // Don't call the super(input) ctor - this is a true delegate and has a new attribute source
        // since we consume
        // the input stream entirely in the first call to incrementToken
        this.inputTokenStream = inputTokenStream;
        this.tokenSeparator = tokenSeparator;
        this.preservePositionIncrements = preservePositionIncrements;
        this.maxGraphExpansions = maxGraphExpansions;
    }

    /// <summary>
    /// Creates a token stream to convert <c>input</c> to a token stream of accepted strings by
    /// its token stream graph.
    /// </summary>
    /// <param name="inputTokenStream">The input/incoming TokenStream</param>
    /// <param name="tokenSeparator">Separator to use for concatenation. Can be null, in this case tokens will
    ///     be concatenated without any separators.</param>
    /// <param name="preservePositionIncrements">Whether to add an empty token for missing positions. The
    ///     effect is a consecutive <see cref="SEP_LABEL"/>. When false, it's as if there were no missing
    ///     positions (we pretend the surrounding tokens were adjacent).</param>
    /// <param name="maxGraphExpansions">If the tokenStream graph has more than this many possible paths
    ///     through, then we'll throw <see cref="TooComplexToDeterminizeException"/> to preserve the
    ///     stability and memory of the machine.</param>
    /// <exception cref="TooComplexToDeterminizeException">if the tokenStream graph has more than <c>maxGraphExpansions</c> expansions</exception>
    public ConcatenateGraphFilter(TokenStream inputTokenStream, char tokenSeparator, bool preservePositionIncrements, int maxGraphExpansions) : this(inputTokenStream, (Rune)tokenSeparator, preservePositionIncrements, maxGraphExpansions)
    {
    }

    /// <summary>
    /// Calls <see cref="ConcatenateGraphFilter(TokenStream)"/>
    /// </summary>
    /// <param name="preserveSep">Whether <see cref="SEP_LABEL"/> should separate the input tokens in the
    ///     concatenated token</param>
    public ConcatenateGraphFilter(TokenStream inputTokenStream, bool preserveSep, bool preservePositionIncrements, int maxGraphExpansions) : this(inputTokenStream, preserveSep ? DEFAULT_TOKEN_SEPARATOR : null, preservePositionIncrements, maxGraphExpansions)
    {
    }

    public override void Reset()
    {
        base.Reset();
        // we only capture this if we really need it to save the UTF-8 to UTF-16 conversion
        // may return null
        charTermAttribute = GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        // make sure the TermToBytesRefAttribute attribute is implemented by our class, not via
        // CharTermAttribute's
        if (Asserts.Enabled && !(GetAttribute<TermToBytesRefAttribute>(typeof(TermToBytesRefAttribute)) is BytesRefBuilderTermAttributeImpl))
            throw new InvalidOperationException("GetAttribute(typeof(TermToBytesRefAttribute))isBytesRefBuilderTermAttributeImpl");
        wasReset = true;
    }

    public override bool IncrementToken()
    {
        if (finiteStrings == null)
        {
            if (wasReset == false)
            {
                throw new InvalidOperationException("reset() missing before incrementToken");
            }

            // lazy init/consume
            Automaton automaton = ToAutomaton(); // calls reset(), incrementToken() repeatedly, and end() on
            // inputTokenStream
            finiteStrings = new LimitedFiniteStringsIterator(automaton, maxGraphExpansions);
            // note: would be nice to know the startOffset but toAutomaton doesn't capture it.  We'll
            // assume 0
            endOffset = inputTokenStream.GetAttribute<OffsetAttribute>(typeof(OffsetAttribute)).EndOffset();
        }

        IntsRef @string = finiteStrings.Next();
        if (@string == null)
        {
            return false;
        }

        ClearAttributes();
        if (finiteStrings.Size() > 1)
        {
            // if number of iterated strings so far is more than one...
            // stacked
            posIncrAtt.SetPositionIncrement(0);
        }

        offsetAtt.SetOffset(0, endOffset);
        // now we have UTF-8
        Lucene.Util.Fst.Util.ToBytesRef(@string, bytesAtt.Builder());
        if (charTermAttribute != null)
        {
            charTermAttribute.SetLength(0);
            charTermAttribute.Append(bytesAtt.ToUTF16());
        }

        return true;
    }

    public override void End()
    {
        base.End();
        if (finiteStrings == null)
        {
            // thus inputTokenStream hasn't yet received end()
            inputTokenStream.End(); // the input TS may really want to see "end()" called even if incrementToken
                                    // hasn't.
        }

        // else we already eagerly consumed inputTokenStream including end()
        if (endOffset != -1)
        {
            offsetAtt.SetOffset(0, endOffset);
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        // delegate lifecycle.  Note toAutomaton does not close the stream
        inputTokenStream.Dispose();
        finiteStrings = null;
        // reset
        wasReset = false;
        // reset
        endOffset = -1;
    }

    /// <summary>
    /// Converts the tokenStream to an automaton, treating the transition labels as utf-8. Does *not*
    /// close it.
    /// </summary>
    public Automaton ToAutomaton()
    {
        return ToAutomaton(false);
    }

    /// <summary>
    /// Converts the tokenStream to an automaton. Does *not* close it.
    /// </summary>
    public Automaton ToAutomaton(bool unicodeAware)
    {
        // TODO refactor this
        // maybe we could hook up a modified automaton from TermAutomatonQuery here?
        // Create corresponding automaton: labels are bytes
        // from each analyzed token, with byte 0 used as
        // separator between tokens:
        TokenStreamToAutomaton tsta;
        if (tokenSeparator != null)
        {
            tsta = new EscapingTokenStreamToAutomaton(tokenSeparator.Value.Value);
        }
        else
        {
            // When we're not preserving sep, we don't steal 0xff
            // byte, so we don't need to do any escaping:
            tsta = new TokenStreamToAutomaton();
        }

        tsta.SetPreservePositionIncrements(preservePositionIncrements);
        tsta.SetUnicodeArcs(unicodeAware);
        Automaton automaton = tsta.ToAutomaton(inputTokenStream);
        // TODO: we can optimize this somewhat by determinizing
        // while we convert
        automaton = ReplaceSep(automaton, tokenSeparator);
        // This automaton should not blow up during determinize:
        return Operations.Determinize(automaton, maxGraphExpansions);
    }

    /// <summary>
    /// Just escapes the <see cref="SEP_LABEL"/> byte with an extra.
    /// </summary>
    private sealed class EscapingTokenStreamToAutomaton : TokenStreamToAutomaton
    {
        internal readonly BytesRefBuilder spare = new BytesRefBuilder();
        internal readonly byte sepLabel;
        public EscapingTokenStreamToAutomaton(int sepLabel)
        {
            if (Asserts.Enabled && !(sepLabel <= byte.MaxValue))
                throw new InvalidOperationException("sepLabel<=byte.MaxValue");
            this.sepLabel = (byte)sepLabel;
        }

        protected override BytesRef ChangeToken(BytesRef @in)
        {
            int upto = 0;
            for (int i = 0; i < @in.length; i++)
            {
                byte b = @in.bytes[@in.offset + i];
                if (b == sepLabel)
                {
                    spare.Grow(upto + 2);
                    spare.SetByteAt(upto++, sepLabel);
                    spare.SetByteAt(upto++, b);
                }
                else
                {
                    spare.Grow(upto + 1);
                    spare.SetByteAt(upto++, b);
                }
            }

            spare.SetLength(upto);
            return spare.Get();
        }
    }

    // Replaces SEP with epsilon or remaps them if
    // we were asked to preserve them:
    private static Automaton ReplaceSep(Automaton a, Rune? tokenSeparator)
    {
        Automaton result = new Automaton();
        // Copy all states over
        int numStates = a.GetNumStates();
        for (int s = 0; s < numStates; s++)
        {
            result.CreateState();
            result.SetAccept(s, a.IsAccept(s));
        }

        // Go in reverse topo sort so we know we only have to
        // make one pass:
        Transition t = new Transition();
        int[] topoSortStates = Operations.TopoSortStates(a);
        for (int i = 0; i < topoSortStates.Length; i++)
        {
            int state = topoSortStates[topoSortStates.Length - 1 - i];
            int count = a.InitTransition(state, t);
            for (int j = 0; j < count; j++)
            {
                a.GetNextTransition(t);
                if (t.min == TokenStreamToAutomaton.POS_SEP)
                {
                    if (Asserts.Enabled && !(t.max == TokenStreamToAutomaton.POS_SEP))
                        throw new InvalidOperationException("t.max==TokenStreamToAutomaton.POS_SEP");
                    if (tokenSeparator != null)
                    {
                        // Remap to tokenSeparator:
                        result.AddTransition(state, t.dest, tokenSeparator.Value.Value);
                    }
                    else
                    {
                        result.AddEpsilon(state, t.dest);
                    }
                }
                else if (t.min == TokenStreamToAutomaton.HOLE)
                {
                    if (Asserts.Enabled && !(t.max == TokenStreamToAutomaton.HOLE))
                        throw new InvalidOperationException("t.max==TokenStreamToAutomaton.HOLE");
                    // Just remove the hole: there will then be two
                    // SEP tokens next to each other, which will only
                    // match another hole at search time.  Note that
                    // it will also match an empty-string token ... if
                    // that's somehow a problem we can always map HOLE
                    // to a dedicated byte (and escape it in the
                    // input).
                    result.AddEpsilon(state, t.dest);
                }
                else
                {
                    result.AddTransition(state, t.dest, t.min, t.max);
                }
            }
        }

        result.FinishState();
        return result;
    }

    /// <summary>
    /// Attribute providing access to the term builder and UTF-16 conversion
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public interface BytesRefBuilderTermAttribute : TermToBytesRefAttribute
    {
        /// <summary>
        /// Returns the builder from which the term is derived.
        /// </summary>
        BytesRefBuilder Builder();
        /// <summary>
        /// Returns the term represented as UTF-16
        /// </summary>
        ICharSequence ToUTF16();
    }

    /// <summary>
    /// Implementation of <see cref="BytesRefBuilderTermAttribute"/>
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public sealed class BytesRefBuilderTermAttributeImpl : AttributeImpl, BytesRefBuilderTermAttribute, TermToBytesRefAttribute
    {
        /*required*/
        private readonly BytesRefBuilder bytes = new BytesRefBuilder();
        private CharsRefBuilder charsRef;
        /// <summary>
        /// Sole constructor no-op
        /// </summary>
        public BytesRefBuilderTermAttributeImpl()
        {
        }

        public BytesRefBuilder Builder()
        {
            return bytes;
        }

        public BytesRef GetBytesRef()
        {
            return bytes.Get();
        }

        public override void Clear()
        {
            bytes.Clear();
        }

        public override void CopyTo(AttributeImpl target)
        {
            BytesRefBuilderTermAttributeImpl other = (BytesRefBuilderTermAttributeImpl)target;
            other.bytes.CopyBytes(bytes);
        }

        public override AttributeImpl Clone()
        {
            BytesRefBuilderTermAttributeImpl other = new BytesRefBuilderTermAttributeImpl();
            CopyTo(other);
            return other;
        }

        public override void ReflectWith(AttributeReflector reflector)
        {
            reflector(typeof(TermToBytesRefAttribute), "bytes", GetBytesRef());
        }

        public ICharSequence ToUTF16()
        {
            if (charsRef == null)
            {
                charsRef = new CharsRefBuilder();
            }

            charsRef.CopyUTF8Bytes(GetBytesRef());
            return charsRef.Get();
        }
    }
}
