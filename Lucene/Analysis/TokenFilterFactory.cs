namespace Lucene.Analysis;

/// <summary>
/// Abstract parent class for analysis factories that create <c>Lucene.Analysis.TokenFilter</c> instances.
/// </summary>
/// <remarks>Since: 3.1</remarks>
public abstract class TokenFilterFactory : AbstractAnalysisFactory
{
    /// <summary>
    /// This static holder class prevents classloading deadlock by delaying init of factories until
    /// needed.
    /// </summary>
    private sealed class Holder
    {
        private static readonly AnalysisSPILoader<TokenFilterFactory> loader = new AnalysisSPILoader<TokenFilterFactory>(typeof(TokenFilterFactory));
        private Holder()
        {
        }

        internal static AnalysisSPILoader<TokenFilterFactory> GetLoader()
        {
            if (loader == null)
            {
                throw new InvalidOperationException("You tried to lookup a TokenFilterFactory by name before all factories could be initialized. " + "This likely happens if you call TokenFilterFactory#forName from a TokenFilterFactory's ctor.");
            }

            return loader;
        }
    }

    /// <summary>
    /// looks up a tokenfilter by name from context classpath
    /// </summary>
    public static TokenFilterFactory ForName(string name, Dictionary<string, string> args)
    {
        return Holder.GetLoader().NewInstance(name, args);
    }

    /// <summary>
    /// looks up a tokenfilter class by name from context classpath
    /// </summary>
    public static Type LookupClass(string name)
    {
        return Holder.GetLoader().LookupClass(name);
    }

    /// <summary>
    /// returns a list of all available tokenfilter names from context classpath
    /// </summary>
    public static ISet<string> AvailableTokenFilters()
    {
        return Holder.GetLoader().AvailableServices();
    }

    /// <summary>
    /// looks up a SPI name for the specified token filter factory
    /// </summary>
    public static string FindSPIName(Type serviceClass)
    {
        try
        {
            return AnalysisSPILoader<TokenFilterFactory>.LookupSPIName(serviceClass);
        }
        catch (NoSuchFieldException e)
        {
            throw new InvalidOperationException(nameof(NoSuchFieldException), e);
        }
        catch (InvalidOperationException e)
        {
            throw new InvalidOperationException(nameof(InvalidOperationException), e);
        }
    }

    /// <summary>
    /// <para>
    /// Reloads the factory list from the given <see cref="ClassLoader"/>. Changes to the factories are
    /// visible after the method ends, all iterators (<see cref="AvailableTokenFilters()"/>,...) stay
    /// consistent.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> Only new factories are added, existing ones are never removed or replaced.
    /// </para>
    /// <para>
    /// <i>This method is expensive and should only be called for discovery of new factories on the
    /// given classpath/classloader!</i>
    /// </para>
    /// </summary>
    public static void ReloadTokenFilters(ClassLoader classloader)
    {
        Holder.GetLoader().Reload(classloader);
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    protected TokenFilterFactory() : base()
    {
    }

    /// <summary>
    /// Initialize this factory via a set of key-value pairs.
    /// </summary>
    protected TokenFilterFactory(IDictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Transform the specified input TokenStream
    /// </summary>
    public abstract TokenStream Create(TokenStream input);
    /// <summary>
    /// Normalize the specified input TokenStream While the default implementation returns input
    /// unchanged, filters that should be applied at normalization time can delegate to <c>create</c>
    /// method.
    /// </summary>
    public virtual TokenStream Normalize(TokenStream input)
    {
        return input;
    }
}
