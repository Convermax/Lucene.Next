using Lucene.Util;

namespace Lucene.Analysis;

/// <summary>
/// Abstract parent class for analysis factories that create <see cref="Tokenizer"/> instances.
/// </summary>
/// <remarks>Since: 3.1</remarks>
public abstract class TokenizerFactory : AbstractAnalysisFactory
{
    /// <summary>
    /// This static holder class prevents classloading deadlock by delaying init of factories until
    /// needed.
    /// </summary>
    private sealed class Holder
    {
        private static readonly AnalysisSPILoader<TokenizerFactory> LOADER = new AnalysisSPILoader<TokenizerFactory>(typeof(TokenizerFactory));
        private Holder()
        {
        }

        internal static AnalysisSPILoader<TokenizerFactory> GetLoader()
        {
            if (LOADER == null)
            {
                throw new InvalidOperationException("You tried to lookup a TokenizerFactory by name before all factories could be initialized. " + "This likely happens if you call TokenizerFactory#forName from a TokenizerFactory ctor.");
            }

            return LOADER;
        }
    }

    /// <summary>
    /// looks up a tokenizer by name from context classpath
    /// </summary>
    public static TokenizerFactory ForName(string name, Dictionary<string, string> args)
    {
        return Holder.GetLoader().NewInstance(name, args);
    }

    /// <summary>
    /// looks up a tokenizer class by name from context classpath
    /// </summary>
    public static Type LookupClass(string name)
    {
        return Holder.GetLoader().LookupClass(name);
    }

    /// <summary>
    /// returns a list of all available tokenizer names from context classpath
    /// </summary>
    public static ISet<string> AvailableTokenizers()
    {
        return Holder.GetLoader().AvailableServices();
    }

    /// <summary>
    /// looks up a SPI name for the specified tokenizer factory
    /// </summary>
    public static string FindSPIName(Type serviceClass)
    {
        try
        {
            return AnalysisSPILoader<TokenizerFactory>.LookupSPIName(serviceClass);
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
    /// visible after the method ends, all iterators (<see cref="AvailableTokenizers()"/>,...) stay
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
    public static void ReloadTokenizers(ClassLoader classloader)
    {
        Holder.GetLoader().Reload(classloader);
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    protected TokenizerFactory() : base()
    {
    }

    /// <summary>
    /// Initialize this factory via a set of key-value pairs.
    /// </summary>
    protected TokenizerFactory(Dictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Creates a TokenStream of the specified input using the default attribute factory.
    /// </summary>
    public Tokenizer Create()
    {
        return Create(TokenStream.DEFAULT_TOKEN_ATTRIBUTE_FACTORY);
    }

    /// <summary>
    /// Creates a TokenStream of the specified input using the given AttributeFactory
    /// </summary>
    public abstract Tokenizer Create(AttributeFactory factory);
}
