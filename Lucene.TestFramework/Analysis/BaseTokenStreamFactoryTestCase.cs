using Lucene.Analysis;
using Lucene.Util;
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
using System.Reflection;

namespace Lucene.Tests.Analysis;
public abstract class BaseTokenStreamFactoryTestCase : BaseTokenStreamTestCase
{
    private AbstractAnalysisFactory AnalysisFactory(Type clazz, Lucene.Util.Version matchVersion, ResourceLoader loader, params string[] keysAndValues)
    {
        if (keysAndValues.Length % 2 == 1)
        {
            throw new ArgumentException("invalid keysAndValues map");
        }

        Dictionary<string, string> args = new Dictionary<string, string>();
        for (int i = 0; i < keysAndValues.Length; i += 2)
        {
            string previous = args.Put(keysAndValues[i], keysAndValues[i + 1]);
            AssertNull("duplicate values for key: " + keysAndValues[i], previous);
        }

        if (matchVersion != null)
        {
            string previous = args.Put("luceneMatchVersion", matchVersion.ToString());
            AssertNull("duplicate values for key: luceneMatchVersion", previous);
        }

        AbstractAnalysisFactory factory = null;
        try
        {
            factory = (AbstractAnalysisFactory)clazz.GetConstructor(typeof(Dictionary<string, string>)).Invoke(new object[] { args });
        }
        catch (TargetInvocationException e)
        {
            // to simplify tests that check for illegal parameters
            if (e.GetCause() is ArgumentException)
            {
                throw (ArgumentException)(e.GetCause());
            }
            else
            {
                throw;
            }
        }

        if (factory is ResourceLoaderAware)
        {
            ((ResourceLoaderAware)(factory)).Inform(loader);
        }

        return factory;
    }

    /// <summary>
    /// Returns a fully initialized TokenizerFactory with the specified name and key-value arguments.
    /// {@link ClasspathResourceLoader} is used for loading resources, so any required ones should be
    /// on the test classpath.
    /// </summary>
    protected virtual TokenizerFactory TokenizerFactory(string name, params string[] keysAndValues)
    {
        return TokenizerFactory(name, Lucene.Util.Version.LATEST, keysAndValues);
    }

    /// <summary>
    /// Returns a fully initialized TokenizerFactory with the specified name and key-value arguments.
    /// {@link ClasspathResourceLoader} is used for loading resources, so any required ones should be
    /// on the test classpath.
    /// </summary>
    protected virtual TokenizerFactory TokenizerFactory(string name, Lucene.Util.Version version, params string[] keysAndValues)
    {
        return TokenizerFactory(name, version, new ClasspathResourceLoader(GetType()), keysAndValues);
    }

    /// <summary>
    /// Returns a fully initialized TokenizerFactory with the specified name, version, resource loader,
    /// and key-value arguments.
    /// </summary>
    protected virtual TokenizerFactory TokenizerFactory(string name, Lucene.Util.Version matchVersion, ResourceLoader loader, params string[] keysAndValues)
    {
        return (TokenizerFactory)(AnalysisFactory(Lucene.Analysis.TokenizerFactory.LookupClass(name), matchVersion, loader, keysAndValues));
    }

    /// <summary>
    /// Returns a fully initialized TokenFilterFactory with the specified name and key-value arguments.
    /// {@link ClasspathResourceLoader} is used for loading resources, so any required ones should be
    /// on the test classpath.
    /// </summary>
    protected virtual TokenFilterFactory TokenFilterFactory(string name, Lucene.Util.Version version, params string[] keysAndValues)
    {
        return TokenFilterFactory(name, version, new ClasspathResourceLoader(GetType()), keysAndValues);
    }

    /// <summary>
    /// Returns a fully initialized TokenFilterFactory with the specified name and key-value arguments.
    /// {@link ClasspathResourceLoader} is used for loading resources, so any required ones should be
    /// on the test classpath.
    /// </summary>
    protected virtual TokenFilterFactory TokenFilterFactory(string name, params string[] keysAndValues)
    {
        return TokenFilterFactory(name, Lucene.Util.Version.LATEST, keysAndValues);
    }

    /// <summary>
    /// Returns a fully initialized TokenFilterFactory with the specified name, version, resource
    /// loader, and key-value arguments.
    /// </summary>
    protected virtual TokenFilterFactory TokenFilterFactory(string name, Lucene.Util.Version matchVersion, ResourceLoader loader, params string[] keysAndValues)
    {
        return (TokenFilterFactory)(AnalysisFactory(Lucene.Analysis.TokenFilterFactory.LookupClass(name), matchVersion, loader, keysAndValues));
    }

    /// <summary>
    /// Returns a fully initialized CharFilterFactory with the specified name and key-value arguments.
    /// {@link ClasspathResourceLoader} is used for loading resources, so any required ones should be
    /// on the test classpath.
    /// </summary>
    protected virtual CharFilterFactory CharFilterFactory(string name, params string[] keysAndValues)
    {
        return CharFilterFactory(name, Lucene.Util.Version.LATEST, new ClasspathResourceLoader(GetType()), keysAndValues);
    }

    /// <summary>
    /// Returns a fully initialized CharFilterFactory with the specified name, version, resource
    /// loader, and key-value arguments.
    /// </summary>
    protected virtual CharFilterFactory CharFilterFactory(string name, Lucene.Util.Version matchVersion, ResourceLoader loader, params string[] keysAndValues)
    {
        return (CharFilterFactory)(AnalysisFactory(Lucene.Analysis.CharFilterFactory.LookupClass(name), matchVersion, loader, keysAndValues));
    }
}