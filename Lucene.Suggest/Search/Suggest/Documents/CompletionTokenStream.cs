using Lucene.Analysis;
using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// A <see cref="ConcatenateGraphFilter"/> but we can set the payload and provide access to config options.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class CompletionTokenStream : TokenFilter
{
    private readonly IPayloadAttribute payloadAttr;

    // package accessible on purpose
    internal readonly TokenStream inputTokenStream;
    internal readonly bool preserveSep;
    internal readonly bool preservePositionIncrements;
    internal readonly int maxGraphExpansions;

    private BytesRef payload; // note doesn't participate in TokenStream lifecycle; it's effectively constant

    internal CompletionTokenStream(TokenStream inputTokenStream) : this(inputTokenStream, ConcatenateGraphFilter.DefaultPreserveSep, ConcatenateGraphFilter.DefaultPreservePositionIncrements, ConcatenateGraphFilter.DefaultMaxGraphExpansions)
    {
    }

    internal CompletionTokenStream(TokenStream inputTokenStream, bool preserveSep, bool preservePositionIncrements, int maxGraphExpansions) : base(new ConcatenateGraphFilter(inputTokenStream, preserveSep, preservePositionIncrements, maxGraphExpansions))
    {
        payloadAttr = AddAttribute<IPayloadAttribute>();
        this.inputTokenStream = inputTokenStream;
        this.preserveSep = preserveSep;
        this.preservePositionIncrements = preservePositionIncrements;
        this.maxGraphExpansions = maxGraphExpansions;
    }

    /// <summary>
    /// Sets a payload available throughout successive token stream enumeration
    /// </summary>
    public void SetPayload(BytesRef payload)
    {
        this.payload = payload;
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            payloadAttr.Payload = payload;
            return true;
        }
        else
        {
            return false;
        }
    }

    /// <summary>
    /// Delegates to...At
    /// </summary>
    /// <seealso cref="ConcatenateGraphFilter.ToAutomaton()"/>
    public Automaton ToAutomaton()
    {
        return ((ConcatenateGraphFilter)input).ToAutomaton();
    }

    /// <summary>
    /// Delegates to...
    /// </summary>
    /// <seealso cref="ConcatenateGraphFilter.ToAutomaton(bool)"/>
    public Automaton ToAutomaton(bool unicodeAware)
    {
        return ((ConcatenateGraphFilter)input).ToAutomaton(unicodeAware);
    }
}
