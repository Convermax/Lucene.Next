using Lucene.Analysis.AnalysisSPILoader;
using Lucene.Analysis;
using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Tokenattributes;
using Lucene.Analysis.Util;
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

namespace Lucene.Analysis.Custom;
public sealed class CustomAnalyzer : Analyzer
{
    /// <summary>
    /// Returns a builder for custom analyzers that loads all resources from Lucene's classloader. All
    /// path names given must be absolute with package prefixes.
    /// </summary>
    public static Lucene.Search.BooleanQuery.Builder Builder()
    {
        return Builder(new ClasspathResourceLoader(typeof(CustomAnalyzer).GetClassLoader()));
    }

    /// <summary>
    /// Returns a builder for custom analyzers that loads all resources from the given file system base
    /// directory. Place, e.g., stop word files there. Files that are not in the given directory are
    /// loaded from Lucene's classloader.
    /// </summary>
    public static Lucene.Search.BooleanQuery.Builder Builder(System.IO.DirectoryInfo configDir)
    {
        return Builder(new FilesystemResourceLoader(configDir, typeof(CustomAnalyzer).GetClassLoader()));
    }

    /// <summary>
    /// Returns a builder for custom analyzers that loads all resources using the given {@link
    /// ResourceLoader}.
    /// </summary>
    public static Lucene.Search.BooleanQuery.Builder Builder(ResourceLoader loader)
    {
        return new Lucene.Search.BooleanQuery.Builder(loader);
    }

    private readonly CharFilterFactory[] charFilters;
    private readonly TokenizerFactory tokenizer;
    private readonly TokenFilterFactory[] tokenFilters;
    private readonly int posIncGap, offsetGap;
    internal CustomAnalyzer(CharFilterFactory[] charFilters, TokenizerFactory tokenizer, TokenFilterFactory[] tokenFilters, int posIncGap, int offsetGap)
    {
        this.charFilters = charFilters;
        this.tokenizer = tokenizer;
        this.tokenFilters = tokenFilters;
        this.posIncGap = posIncGap;
        this.offsetGap = offsetGap;
    }

    protected override System.IO.TextReader InitReader(string fieldName, System.IO.TextReader reader)
    {
        foreach (CharFilterFactory charFilter in charFilters)
        {
            reader = charFilter.Create(reader);
        }

        return reader;
    }

    protected override System.IO.TextReader InitReaderForNormalization(string fieldName, System.IO.TextReader reader)
    {
        foreach (CharFilterFactory charFilter in charFilters)
        {
            reader = charFilter.Normalize(reader);
        }

        return reader;
    }

    protected override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer tk = tokenizer.Create(AttributeFactory(fieldName));
        TokenStream ts = tk;
        foreach (TokenFilterFactory filter in tokenFilters)
        {
            ts = filter.Create(ts);
        }

        return new TokenStreamComponents(tk, ts);
    }

    protected override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        TokenStream result = @in;
        foreach (TokenFilterFactory filter in tokenFilters)
        {
            result = filter.Normalize(result);
        }

        return result;
    }

    public override int GetPositionIncrementGap(string fieldName)
    {
        // use default from Analyzer base class if null
        return (posIncGap == null) ? base.GetPositionIncrementGap(fieldName) : posIncGap.IntValue();
    }

    public override int GetOffsetGap(string fieldName)
    {
        // use default from Analyzer base class if null
        return (offsetGap == null) ? base.GetOffsetGap(fieldName) : offsetGap.IntValue();
    }

    /// <summary>
    /// Returns the list of char filters that are used in this analyzer.
    /// </summary>
    public IList<CharFilterFactory> GetCharFilterFactories()
    {
        return Collections.UnmodifiableList(DummyArrays.AsList(charFilters));
    }

    /// <summary>
    /// Returns the tokenizer that is used in this analyzer.
    /// </summary>
    public TokenizerFactory GetTokenizerFactory()
    {
        return tokenizer;
    }

    /// <summary>
    /// Returns the list of token filters that are used in this analyzer.
    /// </summary>
    public IList<TokenFilterFactory> GetTokenFilterFactories()
    {
        return Collections.UnmodifiableList(DummyArrays.AsList(tokenFilters));
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder(GetType().GetSimpleName()).Append('(');
        foreach (CharFilterFactory filter in charFilters)
        {
            sb.Append(filter).Append(',');
        }

        sb.Append(tokenizer);
        foreach (TokenFilterFactory filter in tokenFilters)
        {
            sb.Append(',').Append(filter);
        }

        return sb.Append(')').ToString();
    }

    /// <summary>
    /// Builder for {@link CustomAnalyzer}.
    /// </summary>
    /// <remarks>
    /// @seeCustomAnalyzer#builder()
    /// @seeCustomAnalyzer#builder(Path)
    /// @seeCustomAnalyzer#builder(ResourceLoader)
    /// </remarks>
    public sealed class Builder
    {
        private readonly ResourceLoader loader;
        private readonly SetOnce<Lucene.Util.Version> defaultMatchVersion = new SetOnce();
        private readonly IList<CharFilterFactory> charFilters = new List();
        private readonly SetOnce<TokenizerFactory> tokenizer = new SetOnce();
        private readonly IList<TokenFilterFactory> tokenFilters = new List();
        private readonly SetOnce<int> posIncGap = new SetOnce();
        private readonly SetOnce<int> offsetGap = new SetOnce();
        private bool componentsAdded = false;
        internal Builder(ResourceLoader loader)
        {
            this.loader = loader;
        }

        /// <summary>
        /// This match version is passed as default to all tokenizers or filters. It is used unless you
        /// pass the parameter {code luceneMatchVersion} explicitly. It defaults to undefined, so the
        /// underlying factory will (in most cases) use {@link Version#LATEST}.
        /// </summary>
        public Lucene.Search.BooleanQuery.Builder WithDefaultMatchVersion(Lucene.Util.Version version)
        {
            Objects.RequireNonNull(version, "version may not be null");
            if (componentsAdded)
            {
                throw new InvalidOperationException("You may only set the default match version before adding tokenizers, " + "token filters, or char filters.");
            }

            this.defaultMatchVersion.Set(version);
            return this;
        }

        /// <summary>
        /// Sets the position increment gap of the analyzer. The default is defined in the analyzer base
        /// class.
        /// </summary>
        /// <remarks>@seeAnalyzer#getPositionIncrementGap(String)</remarks>
        public Lucene.Search.BooleanQuery.Builder WithPositionIncrementGap(int posIncGap)
        {
            if (posIncGap < 0)
            {
                throw new ArgumentException("posIncGap must be >= 0");
            }

            this.posIncGap.Set(posIncGap);
            return this;
        }

        /// <summary>
        /// Sets the offset gap of the analyzer. The default is defined in the analyzer base class.
        /// </summary>
        /// <remarks>@seeAnalyzer#getOffsetGap(String)</remarks>
        public Lucene.Search.BooleanQuery.Builder WithOffsetGap(int offsetGap)
        {
            if (offsetGap < 0)
            {
                throw new ArgumentException("offsetGap must be >= 0");
            }

            this.offsetGap.Set(offsetGap);
            return this;
        }

        /// <summary>
        /// Uses the given tokenizer.
        /// </summary>
        /// <param name = "factory">class that is used to create the tokenizer.</param>
        /// <param name = "params">a list of factory string params as key/value pairs. The number of parameters
        ///     must be an even number, as they are pairs.</param>
        public Lucene.Search.BooleanQuery.Builder WithTokenizer(Type factory, params string[] @params)
        {
            return WithTokenizer(factory, ParamsToMap(@params));
        }

        /// <summary>
        /// Uses the given tokenizer.
        /// </summary>
        /// <param name = "factory">class that is used to create the tokenizer.</param>
        /// <param name = "params">the map of parameters to be passed to factory. The map must be modifiable.</param>
        public Lucene.Search.BooleanQuery.Builder WithTokenizer(Type factory, Dictionary<string, string> @params)
        {
            Objects.RequireNonNull(factory, "Tokenizer factory may not be null");
            tokenizer.Set(ApplyResourceLoader(NewFactoryClassInstance(factory, ApplyDefaultParams(@params))));
            componentsAdded = true;
            return this;
        }

        /// <summary>
        /// Uses the given tokenizer.
        /// </summary>
        /// <param name = "name">is used to look up the factory with {@link TokenizerFactory#forName(String,
        ///     Map)}. The list of possible names can be looked up with {@link
        ///     TokenizerFactory#availableTokenizers()}.</param>
        /// <param name = "params">a list of factory string params as key/value pairs. The number of parameters
        ///     must be an even number, as they are pairs.</param>
        public Lucene.Search.BooleanQuery.Builder WithTokenizer(string name, params string[] @params)
        {
            return WithTokenizer(name, ParamsToMap(@params));
        }

        /// <summary>
        /// Uses the given tokenizer.
        /// </summary>
        /// <param name = "name">is used to look up the factory with {@link TokenizerFactory#forName(String,
        ///     Map)}. The list of possible names can be looked up with {@link
        ///     TokenizerFactory#availableTokenizers()}.</param>
        /// <param name = "params">the map of parameters to be passed to factory. The map must be modifiable.</param>
        public Lucene.Search.BooleanQuery.Builder WithTokenizer(string name, Dictionary<string, string> @params)
        {
            Objects.RequireNonNull(name, "Tokenizer name may not be null");
            tokenizer.Set(ApplyResourceLoader(TokenizerFactory.ForName(name, ApplyDefaultParams(@params))));
            componentsAdded = true;
            return this;
        }

        /// <summary>
        /// Adds the given token filter.
        /// </summary>
        /// <param name = "factory">class that is used to create the token filter.</param>
        /// <param name = "params">a list of factory string params as key/value pairs. The number of parameters
        ///     must be an even number, as they are pairs.</param>
        public Lucene.Search.BooleanQuery.Builder AddTokenFilter(Type factory, params string[] @params)
        {
            return AddTokenFilter(factory, ParamsToMap(@params));
        }

        /// <summary>
        /// Adds the given token filter.
        /// </summary>
        /// <param name = "factory">class that is used to create the token filter.</param>
        /// <param name = "params">the map of parameters to be passed to factory. The map must be modifiable.</param>
        public Lucene.Search.BooleanQuery.Builder AddTokenFilter(Type factory, Dictionary<string, string> @params)
        {
            Objects.RequireNonNull(factory, "TokenFilter name may not be null");
            tokenFilters.Add(ApplyResourceLoader(NewFactoryClassInstance(factory, ApplyDefaultParams(@params))));
            componentsAdded = true;
            return this;
        }

        /// <summary>
        /// Adds the given token filter.
        /// </summary>
        /// <param name = "name">is used to look up the factory with {@link TokenFilterFactory#forName(String,
        ///     Map)}. The list of possible names can be looked up with {@link
        ///     TokenFilterFactory#availableTokenFilters()}.</param>
        /// <param name = "params">a list of factory string params as key/value pairs. The number of parameters
        ///     must be an even number, as they are pairs.</param>
        public Lucene.Search.BooleanQuery.Builder AddTokenFilter(string name, params string[] @params)
        {
            return AddTokenFilter(name, ParamsToMap(@params));
        }

        /// <summary>
        /// Adds the given token filter.
        /// </summary>
        /// <param name = "name">is used to look up the factory with {@link TokenFilterFactory#forName(String,
        ///     Map)}. The list of possible names can be looked up with {@link
        ///     TokenFilterFactory#availableTokenFilters()}.</param>
        /// <param name = "params">the map of parameters to be passed to factory. The map must be modifiable.</param>
        public Lucene.Search.BooleanQuery.Builder AddTokenFilter(string name, Dictionary<string, string> @params)
        {
            Objects.RequireNonNull(name, "TokenFilter name may not be null");
            tokenFilters.Add(ApplyResourceLoader(TokenFilterFactory.ForName(name, ApplyDefaultParams(@params))));
            componentsAdded = true;
            return this;
        }

        private Lucene.Search.BooleanQuery.Builder AddTokenFilter(TokenFilterFactory factory)
        {
            Objects.RequireNonNull(factory, "TokenFilterFactory may not be null");
            tokenFilters.Add(factory);
            componentsAdded = true;
            return this;
        }

        /// <summary>
        /// Adds the given char filter.
        /// </summary>
        /// <param name = "factory">class that is used to create the char filter.</param>
        /// <param name = "params">a list of factory string params as key/value pairs. The number of parameters
        ///     must be an even number, as they are pairs.</param>
        public Lucene.Search.BooleanQuery.Builder AddCharFilter(Type factory, params string[] @params)
        {
            return AddCharFilter(factory, ParamsToMap(@params));
        }

        /// <summary>
        /// Adds the given char filter.
        /// </summary>
        /// <param name = "factory">class that is used to create the char filter.</param>
        /// <param name = "params">the map of parameters to be passed to factory. The map must be modifiable.</param>
        public Lucene.Search.BooleanQuery.Builder AddCharFilter(Type factory, Dictionary<string, string> @params)
        {
            Objects.RequireNonNull(factory, "CharFilter name may not be null");
            charFilters.Add(ApplyResourceLoader(NewFactoryClassInstance(factory, ApplyDefaultParams(@params))));
            componentsAdded = true;
            return this;
        }

        /// <summary>
        /// Adds the given char filter.
        /// </summary>
        /// <param name = "name">is used to look up the factory with {@link CharFilterFactory#forName(String,
        ///     Map)}. The list of possible names can be looked up with {@link
        ///     CharFilterFactory#availableCharFilters()}.</param>
        /// <param name = "params">a list of factory string params as key/value pairs. The number of parameters
        ///     must be an even number, as they are pairs.</param>
        public Lucene.Search.BooleanQuery.Builder AddCharFilter(string name, params string[] @params)
        {
            return AddCharFilter(name, ParamsToMap(@params));
        }

        /// <summary>
        /// Adds the given char filter.
        /// </summary>
        /// <param name = "name">is used to look up the factory with {@link CharFilterFactory#forName(String,
        ///     Map)}. The list of possible names can be looked up with {@link
        ///     CharFilterFactory#availableCharFilters()}.</param>
        /// <param name = "params">the map of parameters to be passed to factory. The map must be modifiable.</param>
        public Lucene.Search.BooleanQuery.Builder AddCharFilter(string name, Dictionary<string, string> @params)
        {
            Objects.RequireNonNull(name, "CharFilter name may not be null");
            charFilters.Add(ApplyResourceLoader(CharFilterFactory.ForName(name, ApplyDefaultParams(@params))));
            componentsAdded = true;
            return this;
        }

        /// <summary>
        /// Add a {@link ConditionalTokenFilterFactory} to the analysis chain
        /// 
        /// <p>TokenFilters added by subsequent calls to {@link ConditionBuilder#addTokenFilter(String,
        /// String...)} and related functions will only be used if the current token matches the
        /// condition. Consumers must call {@link ConditionBuilder#endwhen()} to return to the normal
        /// tokenfilter chain once conditional filters have been added
        /// </summary>
        /// <param name = "name">is used to look up the factory with {@link TokenFilterFactory#forName(String,
        ///     Map)}</param>
        /// <param name = "params">the parameters to be passed to the factory</param>
        public ConditionBuilder When(string name, params string[] @params)
        {
            return When(name, ParamsToMap(@params));
        }

        /// <summary>
        /// Add a {@link ConditionalTokenFilterFactory} to the analysis chain
        /// 
        /// <p>TokenFilters added by subsequent calls to {@link ConditionBuilder#addTokenFilter(String,
        /// String...)} and related functions will only be used if the current token matches the
        /// condition. Consumers must call {@link ConditionBuilder#endwhen()} to return to the normal
        /// tokenfilter chain once conditional filters have been added
        /// </summary>
        /// <param name = "name">is used to look up the factory with {@link TokenFilterFactory#forName(String,
        ///     Map)}</param>
        /// <param name = "params">the parameters to be passed to the factory. The map must be modifiable</param>
        public ConditionBuilder When(string name, Dictionary<string, string> @params)
        {
            Type clazz = TokenFilterFactory.LookupClass(name);
            if (typeof(ConditionalTokenFilterFactory).IsAssignableFrom(clazz) == false)
            {
                throw new ArgumentException("TokenFilterFactory " + name + " is not a ConditionalTokenFilterFactory");
            }

            return When((Type)(clazz), @params);
        }

        /// <summary>
        /// Add a {@link ConditionalTokenFilterFactory} to the analysis chain
        /// 
        /// <p>TokenFilters added by subsequent calls to {@link ConditionBuilder#addTokenFilter(String,
        /// String...)} and related functions will only be used if the current token matches the
        /// condition. Consumers must call {@link ConditionBuilder#endwhen()} to return to the normal
        /// tokenfilter chain once conditional filters have been added
        /// </summary>
        /// <param name = "factory">class that is used to create the ConditionalTokenFilter</param>
        /// <param name = "params">the parameters to be passed to the factory</param>
        public ConditionBuilder When(Type factory, params string[] @params)
        {
            return When(factory, ParamsToMap(@params));
        }

        /// <summary>
        /// Add a {@link ConditionalTokenFilterFactory} to the analysis chain
        /// 
        /// <p>TokenFilters added by subsequent calls to {@link ConditionBuilder#addTokenFilter(String,
        /// String...)} and related functions will only be used if the current token matches the
        /// condition. Consumers must call {@link ConditionBuilder#endwhen()} to return to the normal
        /// tokenfilter chain once conditional filters have been added
        /// </summary>
        /// <param name = "factory">class that is used to create the ConditionalTokenFilter</param>
        /// <param name = "params">the parameters to be passed to the factory. The map must be modifiable</param>
        public ConditionBuilder When(Type factory, Dictionary<string, string> @params)
        {
            return When(NewFactoryClassInstance(factory, ApplyDefaultParams(@params)));
        }

        /// <summary>
        /// Add a {@link ConditionalTokenFilterFactory} to the analysis chain
        /// 
        /// <p>TokenFilters added by subsequent calls to {@link ConditionBuilder#addTokenFilter(String,
        /// String...)} and related functions will only be used if the current token matches the
        /// condition. Consumers must call {@link ConditionBuilder#endwhen()} to return to the normal
        /// tokenfilter chain once conditional filters have been added
        /// </summary>
        public ConditionBuilder When(ConditionalTokenFilterFactory factory)
        {
            return new ConditionBuilder(factory, this);
        }

        /// <summary>
        /// Apply subsequent token filters if the current token's term matches a predicate
        /// 
        /// <p>This is the equivalent of:
        /// 
        /// <pre>
        ///   when(new ConditionalTokenFilterFactory(Collections.emptyMap()) {
        ///      {@code @}Override
        ///      protected ConditionalTokenFilter create(TokenStream input, Function&lt;TokenStream, TokenStream&gt; inner) {
        ///        return new ConditionalTokenFilter(input, inner) {
        ///          CharTermAttribute termAtt = addAttribute(CharTermAttribute.class);
        ///          {@code @}Override
        ///          protected boolean shouldFilter() {
        ///            return predicate.test(termAtt);
        ///          }
        ///        };
        ///      }
        ///   });
        /// </pre>
        /// </summary>
        public ConditionBuilder WhenTerm(Predicate<CharSequence> predicate)
        {
            return new ConditionBuilder(new AnonymousConditionalTokenFilterFactory(Collections.EmptyMap()), this);
        }

        private sealed class AnonymousConditionalTokenFilter : ConditionalTokenFilter
        {
            internal CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
            protected override bool ShouldFilter()
            {
                return predicate.Test(termAtt);
            }
        }

        private sealed class AnonymousConditionalTokenFilterFactory : ConditionalTokenFilterFactory
        {
            protected override ConditionalTokenFilter Create(TokenStream input, Func<TokenStream, TokenStream> inner)
            {
                return new AnonymousConditionalTokenFilter(input, inner);
            }
        }

        /// <summary>
        /// Builds the analyzer.
        /// </summary>
        public CustomAnalyzer Build()
        {
            if (tokenizer.Get() == null)
            {
                throw new InvalidOperationException("You have to set at least a tokenizer.");
            }

            return new CustomAnalyzer(charFilters.ToArray<CharFilterFactory[]>(), tokenizer.Get(), tokenFilters.ToArray<TokenFilterFactory[]>(), posIncGap.Get(), offsetGap.Get());
        }

        private Dictionary<string, string> ApplyDefaultParams(Dictionary<string, string> map)
        {
            Lucene.Util.Version v = defaultMatchVersion.Get();
            if (v != null)
            {
                map.PutIfAbsent(AbstractAnalysisFactory.LUCENE_MATCH_VERSION_PARAM, v.ToString());
            }

            return map;
        }

        private Dictionary<string, string> ParamsToMap(params string[] @params)
        {
            if (@params.Length % 2 != 0)
            {
                throw new ArgumentException("Key-value pairs expected, so the number of params must be even.");
            }

            // Plus 1 since applyDefaultParams will add a default param later.
            Dictionary<string, string> map = HashMap.NewHashMap(@params.Length / 2 + 1);
            for (int i = 0; i < @params.Length; i += 2)
            {
                Objects.RequireNonNull(@params[i], "Key of param may not be null.");
                map.Put(@params[i], @params[i + 1]);
            }

            return map;
        }

        internal T ApplyResourceLoader<T>(T factory)
        {
            if (factory is ResourceLoaderAware rla)
            {
                rla.Inform(loader);
            }

            return factory;
        }
    }

    /// <summary>
    /// Factory class for a {@link ConditionalTokenFilter}
    /// </summary>
    public class ConditionBuilder
    {
        private readonly IList<TokenFilterFactory> innerFilters = new List();
        private readonly ConditionalTokenFilterFactory factory;
        private readonly Lucene.Search.BooleanQuery.Builder parent;
        private ConditionBuilder(ConditionalTokenFilterFactory factory, Lucene.Search.BooleanQuery.Builder parent)
        {
            this.factory = factory;
            this.parent = parent;
        }

        /// <summary>
        /// Adds the given token filter.
        /// </summary>
        /// <param name = "name">is used to look up the factory with {@link TokenFilterFactory#forName(String,
        ///     Map)}. The list of possible names can be looked up with {@link
        ///     TokenFilterFactory#availableTokenFilters()}.</param>
        /// <param name = "params">the map of parameters to be passed to factory. The map must be modifiable.</param>
        public virtual ConditionBuilder AddTokenFilter(string name, Dictionary<string, string> @params)
        {
            innerFilters.Add(TokenFilterFactory.ForName(name, parent.ApplyDefaultParams(@params)));
            return this;
        }

        /// <summary>
        /// Adds the given token filter.
        /// </summary>
        /// <param name = "name">is used to look up the factory with {@link TokenFilterFactory#forName(String,
        ///     Map)}. The list of possible names can be looked up with {@link
        ///     TokenFilterFactory#availableTokenFilters()}.</param>
        /// <param name = "params">the map of parameters to be passed to factory. The map must be modifiable.</param>
        public virtual ConditionBuilder AddTokenFilter(string name, params string[] @params)
        {
            return AddTokenFilter(name, parent.ParamsToMap(@params));
        }

        /// <summary>
        /// Adds the given token filter.
        /// </summary>
        /// <param name = "factory">class that is used to create the token filter.</param>
        /// <param name = "params">the map of parameters to be passed to factory. The map must be modifiable.</param>
        public virtual ConditionBuilder AddTokenFilter(Type factory, Dictionary<string, string> @params)
        {
            innerFilters.Add(NewFactoryClassInstance(factory, parent.ApplyDefaultParams(@params)));
            return this;
        }

        /// <summary>
        /// Adds the given token filter.
        /// </summary>
        /// <param name = "factory">class that is used to create the token filter.</param>
        /// <param name = "params">the map of parameters to be passed to factory. The map must be modifiable.</param>
        public virtual ConditionBuilder AddTokenFilter(Type factory, params string[] @params)
        {
            return AddTokenFilter(factory, parent.ParamsToMap(@params));
        }

        /// <summary>
        /// Close the branch and return to the main analysis chain
        /// </summary>
        public virtual Lucene.Search.BooleanQuery.Builder Endwhen()
        {
            factory.SetInnerFilters(innerFilters);
            parent.ApplyResourceLoader(factory);
            parent.AddTokenFilter(factory);
            return parent;
        }
    }
}