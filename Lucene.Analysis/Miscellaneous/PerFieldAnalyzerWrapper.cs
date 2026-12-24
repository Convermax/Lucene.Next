namespace Lucene.Analysis.Miscellaneous;

public sealed class PerFieldAnalyzerWrapper : DelegatingAnalyzerWrapper
{
    private readonly Analyzer defaultAnalyzer;
    private readonly IDictionary<string, Analyzer> fieldAnalyzers;
    /// <summary>
    /// Constructs with default analyzer.
    /// </summary>
    /// <param name = "defaultAnalyzer">Any fields not specifically defined to use a different analyzer will use
    ///     the one provided here.</param>
    public PerFieldAnalyzerWrapper(Analyzer defaultAnalyzer) : this(defaultAnalyzer, null)
    {
    }

    /// <summary>
    /// Constructs with default analyzer and a map of analyzers to use for specific fields.
    /// </summary>
    /// <param name = "defaultAnalyzer">Any fields not specifically defined to use a different analyzer will use
    ///     the one provided here.</param>
    /// <param name = "fieldAnalyzers">a Map (String field name to the Analyzer) to be used for those fields</param>
    public PerFieldAnalyzerWrapper(Analyzer defaultAnalyzer, Dictionary<string, Analyzer> fieldAnalyzers) : base(PER_FIELD_REUSE_STRATEGY)
    {
        this.defaultAnalyzer = defaultAnalyzer;
        this.fieldAnalyzers = (fieldAnalyzers != null) ? fieldAnalyzers : Collections.EmptyMap<string, Analyzer>();
    }

    protected override Analyzer GetWrappedAnalyzer(string fieldName)
    {
        Analyzer? analyzer = fieldAnalyzers.GetValueOrDefaultNullable(fieldName);
        return (analyzer != null) ? analyzer : defaultAnalyzer;
    }

    public override string ToString()
    {
        return "PerFieldAnalyzerWrapper(" + JavaText.Format(fieldAnalyzers) + ", default=" + defaultAnalyzer + ")";
    }
}
