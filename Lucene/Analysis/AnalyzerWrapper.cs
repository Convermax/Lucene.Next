using Lucene.Util;

namespace Lucene.Analysis;

/// <summary>
/// <para>
/// Extension to <see cref="Analyzer"/> suitable for Analyzers which wrap other Analyzers.
/// </para>
/// <para>
/// <c>GetWrappedAnalyzer(string)</c> allows the Analyzer to wrap multiple Analyzers which are
/// selected on a per field basis.
/// </para>
/// <para>
/// <c>WrapComponents(string, Analyzer.TokenStreamComponents)</c> allows the
/// TokenStreamComponents of the wrapped Analyzer to then be wrapped (such as adding a new <see cref="TokenFilter"/> to form new TokenStreamComponents.
/// </para>
/// <para>
/// <c>WrapReader(string, TextReader)</c> allows the Reader of the wrapped Analyzer to then be
/// wrapped (such as adding a new <see cref="CharFilter"/>.
/// </para>
/// <para>
/// <b>Important:</b> If you do not want to wrap the TokenStream using <c>WrapComponents(string, Analyzer.TokenStreamComponents)</c> or the Reader using <c>WrapReader(string, TextReader)</c> and just delegate to other analyzers (like by field name), use
/// <see cref="DelegatingAnalyzerWrapper"/> as superclass!
/// </para>
/// </summary>
/// <remarks>Since: 4.0.0</remarks>
/// <seealso cref="DelegatingAnalyzerWrapper"/>
public abstract class AnalyzerWrapper : Analyzer
{
    /// <summary>
    /// <para>
    /// Creates a new AnalyzerWrapper with the given reuse strategy.
    /// </para>
    /// <para>
    /// If you want to wrap a single delegate Analyzer you can probably reuse its strategy when
    /// instantiating this subclass: <c>super(delegate.getReuseStrategy());</c>.
    /// </para>
    /// <para>
    /// If you choose different analyzers per field, use <c>PER_FIELD_REUSE_STRATEGY</c>.
    /// </para>
    /// </summary>
    /// <remarks>See <c>GetReuseStrategy()</c></remarks>
    protected AnalyzerWrapper(ReuseStrategy reuseStrategy) : base(reuseStrategy)
    {
    }

    /// <summary>
    /// Retrieves the wrapped Analyzer appropriate for analyzing the field with the given name
    /// </summary>
    /// <param name = "fieldName">Name of the field which is to be analyzed</param>
    /// <returns>Analyzer for the field with the given name. Assumed to be non-null</returns>
    protected abstract Analyzer GetWrappedAnalyzer(string fieldName);
    /// <summary>
    /// Wraps / alters the given TokenStreamComponents, taken from the wrapped Analyzer, to form new
    /// components. It is through this method that new TokenFilters can be added by AnalyzerWrappers.
    /// By default, the given components are returned.
    /// </summary>
    /// <param name = "fieldName">Name of the field which is to be analyzed</param>
    /// <param name = "components">TokenStreamComponents taken from the wrapped Analyzer</param>
    /// <returns>Wrapped / altered TokenStreamComponents.</returns>
    protected virtual TokenStreamComponents WrapComponents(string fieldName, TokenStreamComponents components)
    {
        return components;
    }

    /// <summary>
    /// Wraps / alters the given TokenStream for normalization purposes, taken from the wrapped
    /// Analyzer, to form new components. It is through this method that new TokenFilters can be added
    /// by AnalyzerWrappers. By default, the given token stream are returned.
    /// </summary>
    /// <param name = "fieldName">Name of the field which is to be analyzed</param>
    /// <param name = "in">TokenStream taken from the wrapped Analyzer</param>
    /// <returns>Wrapped / altered TokenStreamComponents.</returns>
    protected virtual TokenStream WrapTokenStreamForNormalization(string fieldName, TokenStream @in)
    {
        return @in;
    }

    /// <summary>
    /// Wraps / alters the given Reader. Through this method AnalyzerWrappers can implement <see cref="InitReader(string, TextReader)"/>. By default, the given reader is returned.
    /// </summary>
    /// <param name="fieldName">name of the field which is to be analyzed</param>
    /// <param name="reader">the reader to wrap</param>
    /// <returns>the wrapped reader</returns>
    protected virtual TextReader WrapReader(string fieldName, TextReader reader)
    {
        return reader;
    }

    /// <summary>
    /// Wraps / alters the given Reader. Through this method AnalyzerWrappers can implement <see cref="InitReaderForNormalization(string, TextReader)"/>. By default, the given reader is returned.
    /// </summary>
    /// <param name="fieldName">name of the field which is to be analyzed</param>
    /// <param name="reader">the reader to wrap</param>
    /// <returns>the wrapped reader</returns>
    protected virtual TextReader WrapReaderForNormalization(string fieldName, TextReader reader)
    {
        return reader;
    }

    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        return WrapComponents(fieldName, GetWrappedAnalyzer(fieldName).CreateComponents(fieldName));
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return WrapTokenStreamForNormalization(fieldName, GetWrappedAnalyzer(fieldName).Normalize(fieldName, @in));
    }

    public override int GetPositionIncrementGap(string fieldName)
    {
        return GetWrappedAnalyzer(fieldName).GetPositionIncrementGap(fieldName);
    }

    public override int GetOffsetGap(string fieldName)
    {
        return GetWrappedAnalyzer(fieldName).GetOffsetGap(fieldName);
    }

    protected internal override TextReader InitReader(string fieldName, TextReader reader)
    {
        return GetWrappedAnalyzer(fieldName).InitReader(fieldName, WrapReader(fieldName, reader));
    }

    protected internal override TextReader InitReaderForNormalization(string fieldName, TextReader reader)
    {
        return GetWrappedAnalyzer(fieldName).InitReaderForNormalization(fieldName, WrapReaderForNormalization(fieldName, reader));
    }

    protected internal override AttributeFactory AttributeFactory(string fieldName)
    {
        return GetWrappedAnalyzer(fieldName).AttributeFactory(fieldName);
    }
}
