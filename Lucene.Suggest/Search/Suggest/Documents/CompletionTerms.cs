using Lucene.Index;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// Wrapped <see cref="Lucene.Index.Terms"/> used by <see cref="SuggestField"/> and <see cref="ContextSuggestField"/> to access corresponding suggester and their attributes
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class CompletionTerms : FilterLeafReader.FilterTerms
{
    private readonly CompletionsTermsReader reader;

    /// <summary>
    /// Creates a completionTerms based on <see cref="CompletionsTermsReader"/>
    /// </summary>
    internal CompletionTerms(Terms @in, CompletionsTermsReader reader) : base(@in)
    {
        this.reader = reader;
    }

    /// <summary>
    /// Returns the type of FST, either <see cref="SuggestField.Type"/> or <see cref="ContextSuggestField.Type"/>
    /// </summary>
    public byte GetSuggestType()
    {
        return (reader != null) ? reader.Type : SuggestField.Type;
    }

    /// <summary>
    /// Returns the minimum weight of all entries in the weighted FST
    /// </summary>
    public long MinWeight => (reader != null) ? reader.MinWeight : 0;

    /// <summary>
    /// Returns the maximum weight of all entries in the weighted FST
    /// </summary>
    public long MaxWeight => (reader != null) ? reader.MaxWeight : 0;

    /// <summary>
    /// Returns a <see cref="NRTSuggester"/> for the field or <c>null</c> if no FST was indexed for
    /// this field
    /// </summary>
    public NRTSuggester Suggester()
    {
        return (reader != null) ? reader.Suggester() : null;
    }
}
