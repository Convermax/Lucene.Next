namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// This analyzer is used to facilitate scenarios where different fields require different analysis
/// techniques. Use the Map argument in [#PerFieldAnalyzerWrapper(Analyzer, java.util.Map)] to add
/// non-default analyzers for fields.
///
/// Example usage:
///
/// ```java
/// Map&lt;String,Analyzer&gt; analyzerPerField = new HashMap&lt;&gt;();
/// analyzerPerField.put("firstname", new KeywordAnalyzer());
/// analyzerPerField.put("lastname", new KeywordAnalyzer());
///
/// PerFieldAnalyzerWrapper aWrapper =
///   new PerFieldAnalyzerWrapper(new StandardAnalyzer(version), analyzerPerField);
/// ```
///
/// In this example, StandardAnalyzer will be used for all fields except "firstname" and "lastname",
/// for which KeywordAnalyzer will be used.
///
/// A PerFieldAnalyzerWrapper can be used like any other analyzer, for both indexing and query
/// parsing.
/// </summary>
/// <remarks>Since: 3.1</remarks>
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
