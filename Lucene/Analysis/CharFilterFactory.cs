namespace Lucene.Analysis;

/// <summary>
/// Abstract parent class for analysis factories that create <see cref="CharFilter"/> instances.
/// </summary>
/// <remarks>Since: 3.1</remarks>
public abstract class CharFilterFactory : AbstractAnalysisFactory
{
    /// <summary>
    /// This static holder class prevents classloading deadlock by delaying init of factories until
    /// needed.
    /// </summary>
    private sealed class Holder
    {
        private static readonly AnalysisSPILoader<CharFilterFactory> loader = new AnalysisSPILoader<CharFilterFactory>(typeof(CharFilterFactory));
        private Holder()
        {
        }

        internal static AnalysisSPILoader<CharFilterFactory> GetLoader()
        {
            if (loader == null)
            {
                throw new InvalidOperationException("You tried to lookup a CharFilterFactory by name before all factories could be initialized. " + "This likely happens if you call CharFilterFactory#forName from a CharFilterFactory's ctor.");
            }

            return loader;
        }
    }

    /// <summary>
    /// looks up a charfilter by name from context classpath
    /// </summary>
    public static CharFilterFactory ForName(string name, Dictionary<string, string> args)
    {
        return Holder.GetLoader().NewInstance(name, args);
    }

    /// <summary>
    /// looks up a charfilter class by name from context classpath
    /// </summary>
    public static Type LookupClass(string name)
    {
        return Holder.GetLoader().LookupClass(name);
    }

    /// <summary>
    /// returns a list of all available charfilter names
    /// </summary>
    public static ISet<string> AvailableCharFilters()
    {
        return Holder.GetLoader().AvailableServices();
    }

    /// <summary>
    /// looks up a SPI name for the specified char filter factory
    /// </summary>
    public static string FindSPIName(Type serviceClass)
    {
        try
        {
            return AnalysisSPILoader<CharFilterFactory>.LookupSPIName(serviceClass);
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
    /// visible after the method ends, all iterators (<see cref="AvailableCharFilters()"/>,...) stay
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
    public static void ReloadCharFilters(ClassLoader classloader)
    {
        Holder.GetLoader().Reload(classloader);
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    protected CharFilterFactory() : base()
    {
    }

    /// <summary>
    /// Initialize this factory via a set of key-value pairs.
    /// </summary>
    protected CharFilterFactory(Dictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Wraps the given Reader with a CharFilter.
    /// </summary>
    public abstract TextReader Create(TextReader input);
    /// <summary>
    /// Normalize the specified input Reader While the default implementation returns input unchanged,
    /// char filters that should be applied at normalization time can delegate to <c>create</c>
    /// method.
    /// </summary>
    public virtual TextReader Normalize(TextReader input)
    {
        return input;
    }
}
