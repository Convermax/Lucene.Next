using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <see cref="SuggestField"/> which additionally takes in a set of contexts. Example usage of adding a
/// suggestion with contexts is as follows:
///
/// <code>
///  document.add(
///   new ContextSuggestField(name, "suggestion", Arrays.asList("context1", "context2"),  4));
/// </code>
///
/// Use <see cref="ContextQuery"/> to boost and/or filter suggestions at query-time. Use <see cref="PrefixCompletionQuery"/>, <see cref="RegexCompletionQuery"/> or <see cref="FuzzyCompletionQuery"/> if context
/// boost/filtering are not needed.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class ContextSuggestField : SuggestField
{
    /// <summary>
    /// Separator used between context value and the suggest field value
    /// </summary>
    public static readonly int ContextSeparator = '\u001D';

    internal new static readonly byte Type = 1;

    private readonly HashSet<string> contexts;

    /// <summary>
    /// Creates a context-enabled suggest field
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">field value to get suggestion on</param>
    /// <param name="weight">field weight</param>
    /// <param name="contexts">associated contexts</param>
    /// <exception cref="ArgumentException">if either the name or value is null, if value is an empty
    ///     string, if the weight is negative, if value or contexts contains any reserved characters</exception>
    public ContextSuggestField(string name, string value, int weight, params string[] contexts) : base(name, value, weight)
    {
        Validate(value);
        ICollection<string> contextColl = contexts != null ? Arrays.AsList(contexts) : Collections.EmptyList<string>();
        this.contexts = new HashSet<string>(contextColl);
    }

    /// <summary>
    /// Expert: Sub-classes can inject contexts at index-time
    /// </summary>
    protected virtual IEnumerable<string> Contexts()
    {
        return contexts;
    }

    protected override CompletionTokenStream WrapTokenStream(TokenStream stream)
    {
        IEnumerable<string> contexts = Contexts();
        foreach (string context in contexts)
        {
            Validate(context);
        }

        CompletionTokenStream completionTokenStream;
        if (stream is CompletionTokenStream)
        {
            // TODO this is awkward; is there a better way avoiding re-creating the chain?
            completionTokenStream = (CompletionTokenStream)stream;
            PrefixTokenFilter prefixTokenFilter = new PrefixTokenFilter(completionTokenStream.inputTokenStream, (char)ContextSeparator, contexts);
            completionTokenStream = new CompletionTokenStream(prefixTokenFilter, completionTokenStream.preserveSep, completionTokenStream.preservePositionIncrements, completionTokenStream.maxGraphExpansions);
        }
        else
        {
            completionTokenStream = new CompletionTokenStream(new PrefixTokenFilter(stream, (char)ContextSeparator, contexts));
        }

        return completionTokenStream;
    }

    protected override byte GetSuggestType()
    {
        return Type;
    }

    /// <summary>
    /// The <see cref="PrefixTokenFilter"/> wraps a <see cref="TokenStream"/> and adds a set prefixes ahead. The
    /// position attribute will not be incremented for the prefixes.
    /// </summary>
    private sealed class PrefixTokenFilter : TokenFilter
    {
        private readonly char separator;
        private readonly ICharTermAttribute termAttr;
        private readonly IPositionIncrementAttribute posAttr;
        private readonly IEnumerable<string> prefixes;

        private IEnumerator<string> currentPrefix;
        private bool hasNextPrefix;

        /// <summary>
        /// Create a new <see cref="PrefixTokenFilter"/>
        /// </summary>
        /// <param name="input"><see cref="TokenStream"/> to wrap</param>
        /// <param name="separator">Character used separate prefixes from other tokens</param>
        /// <param name="prefixes"><see cref="IEnumerable{T}"/> of <see cref="string"/> which keeps all prefixes</param>
        public PrefixTokenFilter(TokenStream input, char separator, IEnumerable<string> prefixes) : base(input)
        {
            termAttr = AddAttribute<ICharTermAttribute>();
            posAttr = AddAttribute<IPositionIncrementAttribute>();
            this.prefixes = prefixes;
            this.currentPrefix = null;
            this.separator = separator;
        }

        public override bool IncrementToken()
        {
            if (currentPrefix != null)
            {
                if (!hasNextPrefix)
                {
                    return input.IncrementToken();
                }
                else
                {
                    posAttr.PositionIncrement = 0;
                }
            }
            else
            {
                currentPrefix = prefixes.GetEnumerator();
                hasNextPrefix = currentPrefix.MoveNext();
                termAttr.SetEmpty();
                posAttr.PositionIncrement = 1;
            }

            termAttr.SetEmpty();
            if (hasNextPrefix)
            {
                termAttr.Append(currentPrefix.Current);
                hasNextPrefix = currentPrefix.MoveNext();
            }

            termAttr.Append(separator);
            return true;
        }

        public override void Reset()
        {
            base.Reset();
            currentPrefix?.Dispose();
            currentPrefix = null;
            hasNextPrefix = false;
        }
    }

    private void Validate(string value)
    {
        for (int i = 0; i < value.Length; i++)
        {
            if (ContextSeparator == value.CharAt(i))
            {
                throw new ArgumentException("Illegal value [" + value + "] UTF-16 codepoint [0x" + Integer.ToHexString((int)value.CharAt(i)) + "] at position " + i + " is a reserved character");
            }
        }
    }
}
