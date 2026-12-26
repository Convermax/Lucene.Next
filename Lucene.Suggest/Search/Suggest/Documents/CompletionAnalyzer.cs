using Lucene.Analysis;
using Lucene.Analysis.Miscellaneous;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <para>
/// Wraps an <see cref="Lucene.Analysis.Analyzer"/> to provide additional completion-only tuning
/// (e.g. preserving token separators, preserving position increments while converting a token stream
/// to an automaton)
/// </para>
/// <para>
/// Can be used to index <see cref="SuggestField"/> and <see cref="ContextSuggestField"/> and as a query
/// analyzer to <see cref="PrefixCompletionQuery"/> amd <see cref="FuzzyCompletionQuery"/>
/// </para>
/// <para>
/// NOTE: In most cases, index and query analyzer should have same values for <see cref="PreservePositionIncrements()"/> and <see cref="PreserveSep()"/>
/// </para>
/// </summary>
/// <remarks>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// <para>Since: 5.1.0</para>
/// </remarks>
public sealed class CompletionAnalyzer : AnalyzerWrapper
{
    /// <summary>
    /// Represent a hole character, inserted by <see cref="Lucene.Analysis.TokenStreamToAutomaton"/>
    /// </summary>
    internal static readonly int HoleCharacter = TokenStreamToAutomaton.Hole;

    private readonly Analyzer analyzer;

    /// <summary>
    /// <para>
    /// Preserve separation between tokens when converting to an automaton
    /// </para>
    /// <para>
    /// Defaults to <c>true</c>
    /// </para>
    /// </summary>
    private readonly bool preserveSep;

    /// <summary>
    /// <para>
    /// Preserve position increments for tokens when converting to an automaton
    /// </para>
    /// <para>
    /// Defaults to <c>true</c>
    /// </para>
    /// </summary>
    private readonly bool preservePositionIncrements;

    /// <summary>
    /// <para>
    /// Sets the maximum number of graph expansions of a completion automaton
    /// </para>
    /// <para>
    /// Defaults to <c>-1</c> (no limit)
    /// </para>
    /// </summary>
    private readonly int maxGraphExpansions;

    /// <summary>
    /// Wraps an analyzer to convert its output token stream to an automaton
    /// </summary>
    /// <param name="analyzer">token stream to be converted to an automaton</param>
    /// <param name="preserveSep">Preserve separation between tokens when converting to an automaton</param>
    /// <param name="preservePositionIncrements">Preserve position increments for tokens when converting to an
    ///     automaton</param>
    /// <param name="maxGraphExpansions">Sets the maximum number of graph expansions of a completion automaton</param>
    public CompletionAnalyzer(Analyzer analyzer, bool preserveSep, bool preservePositionIncrements, int maxGraphExpansions) : base(PerFieldReuseStrategy)
    {
        this.analyzer = analyzer;
        this.preserveSep = preserveSep;
        this.preservePositionIncrements = preservePositionIncrements;
        this.maxGraphExpansions = maxGraphExpansions;
    }

    /// <summary>
    /// Calls <see cref="CompletionAnalyzer(Lucene.Analysis.Analyzer, bool, bool, int)"/>
    /// preserving token separation, position increments and no limit on graph expansions
    /// </summary>
    public CompletionAnalyzer(Analyzer analyzer) : this(analyzer, ConcatenateGraphFilter.DefaultPreserveSep, ConcatenateGraphFilter.DefaultPreservePositionIncrements, ConcatenateGraphFilter.DefaultMaxGraphExpansions)
    {
    }

    /// <summary>
    /// Calls <see cref="CompletionAnalyzer(Lucene.Analysis.Analyzer, bool, bool, int)"/>
    /// with no limit on graph expansions
    /// </summary>
    public CompletionAnalyzer(Analyzer analyzer, bool preserveSep, bool preservePositionIncrements) : this(analyzer, preserveSep, preservePositionIncrements, ConcatenateGraphFilter.DefaultMaxGraphExpansions)
    {
    }

    /// <summary>
    /// Calls <see cref="CompletionAnalyzer(Lucene.Analysis.Analyzer, bool, bool, int)"/>
    /// preserving token separation and position increments
    /// </summary>
    public CompletionAnalyzer(Analyzer analyzer, int maxGraphExpansions) : this(analyzer, ConcatenateGraphFilter.DefaultPreserveSep, ConcatenateGraphFilter.DefaultPreservePositionIncrements, maxGraphExpansions)
    {
    }

    /// <summary>
    /// Returns true if separation between tokens are preserved when converting the token stream to an
    /// automaton
    /// </summary>
    public bool PreserveSep()
    {
        return preserveSep;
    }

    /// <summary>
    /// Returns true if position increments are preserved when converting the token stream to an
    /// automaton
    /// </summary>
    public bool PreservePositionIncrements()
    {
        return preservePositionIncrements;
    }

    protected override Analyzer GetWrappedAnalyzer(string fieldName)
    {
        return analyzer;
    }

    protected override TokenStreamComponents WrapComponents(string fieldName, TokenStreamComponents components)
    {
        CompletionTokenStream tokenStream = new CompletionTokenStream(components.GetTokenStream(), preserveSep, preservePositionIncrements, maxGraphExpansions);
        return new TokenStreamComponents(components.Source, tokenStream);
    }
}
