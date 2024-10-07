using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Analysis;
public abstract class TokenFilterFactory : AbstractAnalysisFactory
{
    /// <summary>
    /// This static holder class prevents classloading deadlock by delaying init of factories until
    /// needed.
    /// </summary>
    private sealed class Holder
    {
        private static readonly AnalysisSPILoader<TokenFilterFactory> LOADER = new AnalysisSPILoader<TokenFilterFactory>(typeof(TokenFilterFactory));
        private Holder()
        {
        }

        internal static AnalysisSPILoader<TokenFilterFactory> GetLoader()
        {
            if (LOADER == null)
            {
                throw new InvalidOperationException("You tried to lookup a TokenFilterFactory by name before all factories could be initialized. " + "This likely happens if you call TokenFilterFactory#forName from a TokenFilterFactory's ctor.");
            }

            return LOADER;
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
    public static HashSet<string> AvailableTokenFilters()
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
        catch (IllegalAccessException e)
        {
            throw new InvalidOperationException(nameof(IllegalAccessException), e);
        }
        catch (InvalidOperationException e)
        {
            throw new InvalidOperationException(nameof(InvalidOperationException), e);
        }
    }

    /// <summary>
    /// Reloads the factory list from the given {@link ClassLoader}. Changes to the factories are
    /// visible after the method ends, all iterators ({@link #availableTokenFilters()},...) stay
    /// consistent.
    /// 
    /// <p><b>NOTE:</b> Only new factories are added, existing ones are never removed or replaced.
    /// 
    /// <p><em>This method is expensive and should only be called for discovery of new factories on the
    /// given classpath/classloader!</em>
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
    protected TokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Transform the specified input TokenStream
    /// </summary>
    public abstract TokenStream Create(TokenStream input);
    /// <summary>
    /// Normalize the specified input TokenStream While the default implementation returns input
    /// unchanged, filters that should be applied at normalization time can delegate to {@code create}
    /// method.
    /// </summary>
    public virtual TokenStream Normalize(TokenStream input)
    {
        return input;
    }
}