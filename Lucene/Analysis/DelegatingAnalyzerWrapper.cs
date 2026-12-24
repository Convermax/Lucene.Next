namespace Lucene.Analysis;

/// <summary>
/// <para>
/// An analyzer wrapper, that doesn't allow to wrap components or readers. By disallowing it, it
/// means that the thread local resources can be delegated to the delegate analyzer, and not also be
/// allocated on this analyzer. This wrapper class is the base class of all analyzers that just
/// delegate to another analyzer, e.g. per field name.
/// </para>
/// <para>
/// This solves the problem of per field analyzer wrapper, where it also maintains a thread local
/// per field token stream components, while it can safely delegate those and not also hold these
/// data structures, which can become expensive memory wise.
/// </para>
/// <para>
/// <b>Please note:</b> This analyzer uses a private <see cref="Lucene.Analysis.Analyzer.ReuseStrategy"/>, which is
/// returned by <c>GetReuseStrategy()</c>. This strategy is used when delegating. If you wrap this
/// analyzer again and reuse this strategy, no delegation is done and the given fallback is used.
/// </para>
/// </summary>
/// <remarks>Since: 4.10.0</remarks>
public abstract class DelegatingAnalyzerWrapper : AnalyzerWrapper
{
    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="fallbackStrategy">is the strategy to use if delegation is not possible This is to support
    ///     the common pattern: <c>new OtherWrapper(thisWrapper.getReuseStrategy())</c></param>
    protected DelegatingAnalyzerWrapper(ReuseStrategy fallbackStrategy) : base(new DelegatingReuseStrategy(fallbackStrategy))
    {
        // häckidy-hick-hack, because we cannot call super() with a reference to "this":
        ((DelegatingReuseStrategy)GetReuseStrategy()).wrapper = this;
    }

    protected override TokenStreamComponents WrapComponents(string fieldName, TokenStreamComponents components)
    {
        return base.WrapComponents(fieldName, components);
    }

    protected override TokenStream WrapTokenStreamForNormalization(string fieldName, TokenStream @in)
    {
        return base.WrapTokenStreamForNormalization(fieldName, @in);
    }

    protected override TextReader WrapReader(string fieldName, TextReader reader)
    {
        return base.WrapReader(fieldName, reader);
    }

    protected override TextReader WrapReaderForNormalization(string fieldName, TextReader reader)
    {
        return base.WrapReaderForNormalization(fieldName, reader);
    }

    private sealed class DelegatingReuseStrategy : ReuseStrategy
    {
        internal DelegatingAnalyzerWrapper wrapper;
        private readonly ReuseStrategy fallbackStrategy;
        internal DelegatingReuseStrategy(ReuseStrategy fallbackStrategy)
        {
            this.fallbackStrategy = fallbackStrategy;
        }

        public override TokenStreamComponents GetReusableComponents(Analyzer analyzer, string fieldName)
        {
            if (analyzer == wrapper)
            {
                Analyzer wrappedAnalyzer = wrapper.GetWrappedAnalyzer(fieldName);
                return wrappedAnalyzer.GetReuseStrategy().GetReusableComponents(wrappedAnalyzer, fieldName);
            }
            else
            {
                return fallbackStrategy.GetReusableComponents(analyzer, fieldName);
            }
        }

        public override void SetReusableComponents(Analyzer analyzer, string fieldName, TokenStreamComponents components)
        {
            if (analyzer == wrapper)
            {
                Analyzer wrappedAnalyzer = wrapper.GetWrappedAnalyzer(fieldName);
                wrappedAnalyzer.GetReuseStrategy().SetReusableComponents(wrappedAnalyzer, fieldName, components);
            }
            else
            {
                fallbackStrategy.SetReusableComponents(analyzer, fieldName, components);
            }
        }
    }
}
