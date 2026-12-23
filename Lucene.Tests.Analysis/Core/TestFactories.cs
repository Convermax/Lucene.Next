using Lucene.Analysis;
using Lucene.Analysis.Boost;
using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Th;
using Lucene.Tests.Analysis;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Tests.Util;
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
using Version = Lucene.Util.Version;
using System.Reflection;
using System.Linq.Expressions;

namespace Lucene.Analysis.Core;
[Nightly]
public class TestFactories : BaseTokenStreamTestCase
{
    /// <summary>
    /// Factories that are excluded from testing it with random data
    /// </summary>
    private static readonly HashSet<Type> EXCLUDE_FACTORIES_RANDOM_DATA = Set.Of(typeof(DelimitedTermFrequencyTokenFilterFactory), typeof(DelimitedBoostTokenFilterFactory));
    public virtual void Test()
    {
        foreach (string tokenizer in TokenizerFactory.AvailableTokenizers())
        {
            // BreakIterator has no Thai dictionary segmentation (see docs/java-to-csharp.md).
            if ("thai".Equals(tokenizer) && !ThaiTokenizer.DBBI_AVAILABLE)
                continue;
            DoTestTokenizer(tokenizer);
        }

        foreach (string tokenFilter in TokenFilterFactory.AvailableTokenFilters())
        {
            DoTestTokenFilter(tokenFilter);
        }

        foreach (string charFilter in CharFilterFactory.AvailableCharFilters())
        {
            DoTestCharFilter(charFilter);
        }
    }

    private void DoTestTokenizer(string tokenizer)
    {
        Type factoryClazz = TokenizerFactory.LookupClass(tokenizer);
        TokenizerFactory factory = (TokenizerFactory)(Initialize(factoryClazz));
        if (factory != null)
        {
            // we managed to fully create an instance. check a few more things:
            if (!EXCLUDE_FACTORIES_RANDOM_DATA.Contains(factory.GetType()))
            {
                // beast it just a little, it shouldnt throw exceptions:
                // (it should have thrown them in initialize)
                Analyzer a = new FactoryAnalyzer(factory, null, null);
                CheckRandomData(Random(), a, 3, 20, false, false);
                a.Dispose();
            }
        }
    }

    private void DoTestTokenFilter(string tokenfilter)
    {
        Type factoryClazz = TokenFilterFactory.LookupClass(tokenfilter);
        TokenFilterFactory factory = (TokenFilterFactory)(Initialize(factoryClazz));
        if (factory != null)
        {
            // we managed to fully create an instance. check a few more things:
            if (!EXCLUDE_FACTORIES_RANDOM_DATA.Contains(factory.GetType()))
            {
                // beast it just a little, it shouldnt throw exceptions:
                // (it should have thrown them in initialize)
                Analyzer a = new FactoryAnalyzer(assertingTokenizer, factory, null);
                CheckRandomData(Random(), a, 3, 20, false, false);
                a.Dispose();
            }
        }
    }

    private void DoTestCharFilter(string charfilter)
    {
        Type factoryClazz = CharFilterFactory.LookupClass(charfilter);
        CharFilterFactory factory = (CharFilterFactory)(Initialize(factoryClazz));
        if (factory != null)
        {
            // we managed to fully create an instance. check a few more things:
            if (!EXCLUDE_FACTORIES_RANDOM_DATA.Contains(factory.GetType()))
            {
                // beast it just a little, it shouldnt throw exceptions:
                // (it should have thrown them in initialize)
                Analyzer a = new FactoryAnalyzer(assertingTokenizer, null, factory);
                CheckRandomData(Random(), a, 3, 20, false, false);
                a.Dispose();
            }
        }
    }

    /// <summary>
    /// tries to initialize a factory with no arguments
    /// </summary>
    private AbstractAnalysisFactory Initialize(Type factoryClazz)
    {
        Dictionary<string, string> args = new Dictionary<string, string>();
        args.Put("luceneMatchVersion", Version.LATEST.ToString());
        ConstructorInfo ctor;
        try
        {
            ctor = factoryClazz.GetConstructor(typeof(Dictionary<string, string>));
        }
        catch (Exception e)
        {
            throw new Exception("factory '" + factoryClazz + "' does not have a proper ctor!", e);
        }

        AbstractAnalysisFactory factory = null;
        try
        {
            factory = ctor.NewInstance<AbstractAnalysisFactory>(args);
        }
        catch (MissingMethodException e)
        {
            throw new Exception(nameof(MissingMethodException), e);
        }
        catch (MethodAccessException e)
        {
            throw new Exception(nameof(MethodAccessException), e);
        }
        catch (TargetInvocationException e)
        {
            if (e.GetCause() is ArgumentException)
            {
                // it's ok if we dont provide the right parameters to throw this
                return null;
            }
        }

        if (factory is ResourceLoaderAware)
        {
            try
            {
                ((ResourceLoaderAware)(factory)).Inform(new StringMockResourceLoader(""));
            }
            catch (System.IO.IOException _)
            {
            }
            catch (ArgumentException _)
            {
            }
        }

        return factory;
    }

    // some silly classes just so we can use checkRandomData
    private TokenizerFactory assertingTokenizer = new AnonymousTokenizerFactory(new Dictionary<string, string>());
    private sealed class AnonymousTokenizerFactory : TokenizerFactory
    {
        public AnonymousTokenizerFactory(Dictionary<string, string> args) : base(args)
        {
        }

        public override MockTokenizer Create(AttributeFactory factory)
        {
            return new MockTokenizer(factory);
        }
    }

    private class FactoryAnalyzer : Analyzer
    {
        internal readonly TokenizerFactory tokenizer;
        internal readonly CharFilterFactory charFilter;
        internal readonly TokenFilterFactory tokenfilter;
        internal FactoryAnalyzer(TokenizerFactory tokenizer, TokenFilterFactory tokenfilter, CharFilterFactory charFilter)
        {
            if (Asserts.Enabled && !(tokenizer != null))
                throw new InvalidOperationException("tokenizer!=null");
            this.tokenizer = tokenizer;
            this.charFilter = charFilter;
            this.tokenfilter = tokenfilter;
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tf = tokenizer.Create(NewAttributeFactory());
            if (tokenfilter != null)
            {
                return new TokenStreamComponents(tf, tokenfilter.Create(tf));
            }
            else
            {
                return new TokenStreamComponents(tf);
            }
        }

        public override System.IO.TextReader InitReader(string fieldName, System.IO.TextReader reader)
        {
            if (charFilter != null)
            {
                return charFilter.Create(reader);
            }
            else
            {
                return reader;
            }
        }
    }
}