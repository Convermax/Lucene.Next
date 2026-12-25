using System.Text;
using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.TokenAttributes;
using Lucene.Analysis.Util;
using Lucene.Util;
using static Lucene.Analysis.AnalysisSPILoader;

namespace Lucene.Analysis.Custom;

/// <summary>
/// <para>
/// A general-purpose Analyzer that can be created with a builder-style API. Under the hood it uses
/// the factory classes <see cref="Lucene.Analysis.TokenizerFactory"/>, <see cref="Lucene.Analysis.TokenFilterFactory"/>, and <see cref="Lucene.Analysis.CharFilterFactory"/>.
/// </para>
/// <para>
/// You can create an instance of this Analyzer using the builder by passing the SPI names (as
/// defined by <c>java.util.ServiceLoader</c> interface) to it:
/// </para>
/// <code>
/// Analyzer ana = CustomAnalyzer.builder(Paths.get(&quot;/path/to/config/dir&quot;))
///   .withTokenizer(StandardTokenizerFactory.NAME)
///   .addTokenFilter(LowerCaseFilterFactory.NAME)
///   .addTokenFilter(StopFilterFactory.NAME, &quot;ignoreCase&quot;, &quot;false&quot;, &quot;words&quot;, &quot;stopwords.txt&quot;, &quot;format&quot;, &quot;wordset&quot;)
///   .build();
/// </code>
/// <para>
/// The parameters passed to components are also used by Apache Solr and are documented on their
/// corresponding factory classes. Refer to documentation of subclasses of <see cref="Lucene.Analysis.TokenizerFactory"/>,
/// <see cref="Lucene.Analysis.TokenFilterFactory"/>, and <see cref="Lucene.Analysis.CharFilterFactory"/>.
/// </para>
/// <para>
/// This is the same as the above:
/// </para>
/// <code>
/// Analyzer ana = CustomAnalyzer.builder(Paths.get(&quot;/path/to/config/dir&quot;))
///   .withTokenizer(&quot;standard&quot;)
///   .addTokenFilter(&quot;lowercase&quot;)
///   .addTokenFilter(&quot;stop&quot;, &quot;ignoreCase&quot;, &quot;false&quot;, &quot;words&quot;, &quot;stopwords.txt&quot;, &quot;format&quot;, &quot;wordset&quot;)
///   .build();
/// </code>
/// <para>
/// The list of names to be used for components can be looked up through: <see cref="Lucene.Analysis.TokenizerFactory.AvailableTokenizers()"/>, <see cref="Lucene.Analysis.TokenFilterFactory.AvailableTokenFilters()"/>, and
/// <see cref="Lucene.Analysis.CharFilterFactory.AvailableCharFilters()"/>.
/// </para>
/// <para>
/// You can create conditional branches in the analyzer by using <c>Builder.When(string, string[])</c> and <c>Builder.WhenTerm(Predicate)</c>:
/// </para>
/// <code>
/// Analyzer ana = CustomAnalyzer.builder()
///    .withTokenizer(&quot;standard&quot;)
///    .addTokenFilter(&quot;lowercase&quot;)
///    .whenTerm(t -&gt; t.length() &gt; 10)
///      .addTokenFilter(&quot;reversestring&quot;)
///    .endwhen()
///    .build();
/// </code>
/// </summary>
/// <remarks>Since: 5.0.0</remarks>
public sealed class CustomAnalyzer : Analyzer
{
    /// <summary>
    /// Returns a builder for custom analyzers that loads all resources from Lucene's classloader. All
    /// path names given must be absolute with package prefixes.
    /// </summary>
    public static BuilderClass Builder()
    {
        return Builder(new ClasspathResourceLoader(typeof(CustomAnalyzer).GetClassLoader()));
    }

    /// <summary>
    /// Returns a builder for custom analyzers that loads all resources from the given file system base
    /// directory. Place, e.g., stop word files there. Files that are not in the given directory are
    /// loaded from Lucene's classloader.
    /// </summary>
    public static BuilderClass Builder(DirectoryInfo configDir)
    {
        return Builder(new FilesystemResourceLoader(configDir, typeof(CustomAnalyzer).GetClassLoader()));
    }

    /// <summary>
    /// Returns a builder for custom analyzers that loads all resources using the given <see cref="IResourceLoader"/>.
    /// </summary>
    public static BuilderClass Builder(IResourceLoader loader)
    {
        return new BuilderClass(loader);
    }

    private readonly CharFilterFactory[] charFilters;
    private readonly TokenizerFactory tokenizer;
    private readonly TokenFilterFactory[] tokenFilters;
    private readonly int? posIncGap, offsetGap;
    internal CustomAnalyzer(CharFilterFactory[] charFilters, TokenizerFactory tokenizer, TokenFilterFactory[] tokenFilters, int? posIncGap, int? offsetGap)
    {
        this.charFilters = charFilters;
        this.tokenizer = tokenizer;
        this.tokenFilters = tokenFilters;
        this.posIncGap = posIncGap;
        this.offsetGap = offsetGap;
    }

    protected override TextReader InitReader(string fieldName, TextReader reader)
    {
        foreach (CharFilterFactory charFilter in charFilters)
        {
            reader = charFilter.Create(reader);
        }

        return reader;
    }

    protected override TextReader InitReaderForNormalization(string fieldName, TextReader reader)
    {
        foreach (CharFilterFactory charFilter in charFilters)
        {
            reader = charFilter.Normalize(reader);
        }

        return reader;
    }

    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer tk = tokenizer.Create(AttributeFactory(fieldName));
        TokenStream ts = tk;
        foreach (TokenFilterFactory filter in tokenFilters)
        {
            ts = filter.Create(ts);
        }

        return new TokenStreamComponents(tk, ts);
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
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
        return Collections.UnmodifiableList(Arrays.AsList(charFilters));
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
        return Collections.UnmodifiableList(Arrays.AsList(tokenFilters));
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
    /// Builder for <see cref="CustomAnalyzer"/>.
    /// </summary>
    /// <seealso cref="CustomAnalyzer.Builder()"/>
    /// <seealso cref="CustomAnalyzer.Builder()"/>
    /// <seealso cref="CustomAnalyzer.Builder(IResourceLoader)"/>
    public sealed class BuilderClass
    {
        private readonly IResourceLoader loader;
        private readonly SetOnce<Version> defaultMatchVersion = new SetOnce<Version>();
        private readonly IList<CharFilterFactory> charFilters = new List<CharFilterFactory>();
        private readonly SetOnce<TokenizerFactory> tokenizer = new SetOnce<TokenizerFactory>();
        private readonly IList<TokenFilterFactory> tokenFilters = new List<TokenFilterFactory>();
        private readonly SetOnce<int> posIncGap = new SetOnce<int>();
        private readonly SetOnce<int> offsetGap = new SetOnce<int>();
        private bool componentsAdded = false;
        internal BuilderClass(IResourceLoader loader)
        {
            this.loader = loader;
        }

        /// <summary>
        /// This match version is passed as default to all tokenizers or filters. It is used unless you
        /// pass the parameter {code luceneMatchVersion} explicitly. It defaults to undefined, so the
        /// underlying factory will (in most cases) use <c>Version.LATEST</c>.
        /// </summary>
        public BuilderClass WithDefaultMatchVersion(Version version)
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
        /// <seealso cref="Lucene.Analysis.Analyzer.GetPositionIncrementGap(string)"/>
        public BuilderClass WithPositionIncrementGap(int posIncGap)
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
        /// <seealso cref="Lucene.Analysis.Analyzer.GetOffsetGap(string)"/>
        public BuilderClass WithOffsetGap(int offsetGap)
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
        public BuilderClass WithTokenizer(Type factory, params string[] @params)
        {
            return WithTokenizer(factory, ParamsToMap(@params));
        }

        /// <summary>
        /// Uses the given tokenizer.
        /// </summary>
        /// <param name = "factory">class that is used to create the tokenizer.</param>
        /// <param name = "params">the map of parameters to be passed to factory. The map must be modifiable.</param>
        public BuilderClass WithTokenizer(Type factory, Dictionary<string, string> @params)
        {
            Objects.RequireNonNull(factory, "Tokenizer factory may not be null");
            tokenizer.Set(ApplyResourceLoader(NewFactoryClassInstance<TokenizerFactory>(factory, ApplyDefaultParams(@params))));
            componentsAdded = true;
            return this;
        }

        /// <summary>
        /// Uses the given tokenizer.
        /// </summary>
        /// <param name="name">is used to look up the factory with <see cref="Lucene.Analysis.TokenizerFactory.ForName(string, Dictionary{string, string})"/>. The list of possible names can be looked up with <see cref="Lucene.Analysis.TokenizerFactory.AvailableTokenizers()"/>.</param>
        /// <param name="params">a list of factory string params as key/value pairs. The number of parameters
        ///     must be an even number, as they are pairs.</param>
        public BuilderClass WithTokenizer(string name, params string[] @params)
        {
            return WithTokenizer(name, ParamsToMap(@params));
        }

        /// <summary>
        /// Uses the given tokenizer.
        /// </summary>
        /// <param name="name">is used to look up the factory with <see cref="Lucene.Analysis.TokenizerFactory.ForName(string, Dictionary{string, string})"/>. The list of possible names can be looked up with <see cref="Lucene.Analysis.TokenizerFactory.AvailableTokenizers()"/>.</param>
        /// <param name="params">the map of parameters to be passed to factory. The map must be modifiable.</param>
        public BuilderClass WithTokenizer(string name, Dictionary<string, string> @params)
        {
            Objects.RequireNonNull(name, "Tokenizer name may not be null");
            tokenizer.Set(ApplyResourceLoader(TokenizerFactory.ForName(name, ApplyDefaultParams(@params))));
            componentsAdded = true;
            return this;
        }

        public BuilderClass WithTokenizer(string name, IDictionary<string, string> @params)
        {
            if (@params is Dictionary<string, string> dict)
                return WithTokenizer(name, dict);
            Objects.RequireNonNull(name, "Tokenizer name may not be null");
            Dictionary<string, string> copy = new Dictionary<string, string>(@params);
            TokenizerFactory factory = TokenizerFactory.ForName(name, ApplyDefaultParams(copy));
            foreach (string key in new List<string>(@params.Keys))
            {
                if (!copy.ContainsKey(key))
                    @params.Remove(key);
            }
            tokenizer.Set(ApplyResourceLoader(factory));
            componentsAdded = true;
            return this;
        }

        /// <summary>
        /// Adds the given token filter.
        /// </summary>
        /// <param name = "factory">class that is used to create the token filter.</param>
        /// <param name = "params">a list of factory string params as key/value pairs. The number of parameters
        ///     must be an even number, as they are pairs.</param>
        public BuilderClass AddTokenFilter(Type factory, params string[] @params)
        {
            return AddTokenFilter(factory, ParamsToMap(@params));
        }

        /// <summary>
        /// Adds the given token filter.
        /// </summary>
        /// <param name = "factory">class that is used to create the token filter.</param>
        /// <param name = "params">the map of parameters to be passed to factory. The map must be modifiable.</param>
        public BuilderClass AddTokenFilter(Type factory, Dictionary<string, string> @params)
        {
            Objects.RequireNonNull(factory, "TokenFilter name may not be null");
            tokenFilters.Add(ApplyResourceLoader(NewFactoryClassInstance<TokenFilterFactory>(factory, ApplyDefaultParams(@params))));
            componentsAdded = true;
            return this;
        }

        /// <summary>
        /// Adds the given token filter.
        /// </summary>
        /// <param name="name">is used to look up the factory with <see cref="Lucene.Analysis.TokenFilterFactory.ForName(string, Dictionary{string, string})"/>. The list of possible names can be looked up with <see cref="Lucene.Analysis.TokenFilterFactory.AvailableTokenFilters()"/>.</param>
        /// <param name="params">a list of factory string params as key/value pairs. The number of parameters
        ///     must be an even number, as they are pairs.</param>
        public BuilderClass AddTokenFilter(string name, params string[] @params)
        {
            return AddTokenFilter(name, ParamsToMap(@params));
        }

        /// <summary>
        /// Adds the given token filter.
        /// </summary>
        /// <param name="name">is used to look up the factory with <see cref="Lucene.Analysis.TokenFilterFactory.ForName(string, Dictionary{string, string})"/>. The list of possible names can be looked up with <see cref="Lucene.Analysis.TokenFilterFactory.AvailableTokenFilters()"/>.</param>
        /// <param name="params">the map of parameters to be passed to factory. The map must be modifiable.</param>
        public BuilderClass AddTokenFilter(string name, Dictionary<string, string> @params)
        {
            Objects.RequireNonNull(name, "TokenFilter name may not be null");
            tokenFilters.Add(ApplyResourceLoader(TokenFilterFactory.ForName(name, ApplyDefaultParams(@params))));
            componentsAdded = true;
            return this;
        }

        public BuilderClass AddTokenFilter(string name, IDictionary<string, string> @params)
        {
            if (@params is Dictionary<string, string> dict)
                return AddTokenFilter(name, dict);
            Objects.RequireNonNull(name, "TokenFilter name may not be null");
            Dictionary<string, string> copy = new Dictionary<string, string>(@params);
            TokenFilterFactory factory = TokenFilterFactory.ForName(name, ApplyDefaultParams(copy));
            foreach (string key in new List<string>(@params.Keys))
            {
                if (!copy.ContainsKey(key))
                    @params.Remove(key);
            }
            tokenFilters.Add(ApplyResourceLoader(factory));
            componentsAdded = true;
            return this;
        }

        internal BuilderClass AddTokenFilter(TokenFilterFactory factory)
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
        public BuilderClass AddCharFilter(Type factory, params string[] @params)
        {
            return AddCharFilter(factory, ParamsToMap(@params));
        }

        /// <summary>
        /// Adds the given char filter.
        /// </summary>
        /// <param name = "factory">class that is used to create the char filter.</param>
        /// <param name = "params">the map of parameters to be passed to factory. The map must be modifiable.</param>
        public BuilderClass AddCharFilter(Type factory, Dictionary<string, string> @params)
        {
            Objects.RequireNonNull(factory, "CharFilter name may not be null");
            charFilters.Add(ApplyResourceLoader(NewFactoryClassInstance<CharFilterFactory>(factory, ApplyDefaultParams(@params))));
            componentsAdded = true;
            return this;
        }

        /// <summary>
        /// Adds the given char filter.
        /// </summary>
        /// <param name="name">is used to look up the factory with <see cref="Lucene.Analysis.CharFilterFactory.ForName(string, Dictionary{string, string})"/>. The list of possible names can be looked up with <see cref="Lucene.Analysis.CharFilterFactory.AvailableCharFilters()"/>.</param>
        /// <param name="params">a list of factory string params as key/value pairs. The number of parameters
        ///     must be an even number, as they are pairs.</param>
        public BuilderClass AddCharFilter(string name, params string[] @params)
        {
            return AddCharFilter(name, ParamsToMap(@params));
        }

        /// <summary>
        /// Adds the given char filter.
        /// </summary>
        /// <param name="name">is used to look up the factory with <see cref="Lucene.Analysis.CharFilterFactory.ForName(string, Dictionary{string, string})"/>. The list of possible names can be looked up with <see cref="Lucene.Analysis.CharFilterFactory.AvailableCharFilters()"/>.</param>
        /// <param name="params">the map of parameters to be passed to factory. The map must be modifiable.</param>
        public BuilderClass AddCharFilter(string name, Dictionary<string, string> @params)
        {
            Objects.RequireNonNull(name, "CharFilter name may not be null");
            charFilters.Add(ApplyResourceLoader(CharFilterFactory.ForName(name, ApplyDefaultParams(@params))));
            componentsAdded = true;
            return this;
        }

        public BuilderClass AddCharFilter(string name, IDictionary<string, string> @params)
        {
            if (@params is Dictionary<string, string> dict)
                return AddCharFilter(name, dict);
            Objects.RequireNonNull(name, "CharFilter name may not be null");
            Dictionary<string, string> copy = new Dictionary<string, string>(@params);
            CharFilterFactory factory = CharFilterFactory.ForName(name, ApplyDefaultParams(copy));
            foreach (string key in new List<string>(@params.Keys))
            {
                if (!copy.ContainsKey(key))
                    @params.Remove(key);
            }
            charFilters.Add(ApplyResourceLoader(factory));
            componentsAdded = true;
            return this;
        }

        /// <summary>
        /// <para>
        /// Add a <see cref="ConditionalTokenFilterFactory"/> to the analysis chain
        /// </para>
        /// <para>
        /// TokenFilters added by subsequent calls to <see cref="Lucene.Analysis.Custom.CustomAnalyzer.ConditionBuilder.AddTokenFilter(string, string[])"/> and related functions will only be used if the current token matches the
        /// condition. Consumers must call <see cref="Lucene.Analysis.Custom.CustomAnalyzer.ConditionBuilder.Endwhen()"/> to return to the normal
        /// tokenfilter chain once conditional filters have been added
        /// </para>
        /// </summary>
        /// <param name="name">is used to look up the factory with <see cref="Lucene.Analysis.TokenFilterFactory.ForName(string, Dictionary{string, string})"/></param>
        /// <param name="params">the parameters to be passed to the factory</param>
        public ConditionBuilder When(string name, params string[] @params)
        {
            return When(name, ParamsToMap(@params));
        }

        /// <summary>
        /// <para>
        /// Add a <see cref="ConditionalTokenFilterFactory"/> to the analysis chain
        /// </para>
        /// <para>
        /// TokenFilters added by subsequent calls to <see cref="Lucene.Analysis.Custom.CustomAnalyzer.ConditionBuilder.AddTokenFilter(string, string[])"/> and related functions will only be used if the current token matches the
        /// condition. Consumers must call <see cref="Lucene.Analysis.Custom.CustomAnalyzer.ConditionBuilder.Endwhen()"/> to return to the normal
        /// tokenfilter chain once conditional filters have been added
        /// </para>
        /// </summary>
        /// <param name="name">is used to look up the factory with <see cref="Lucene.Analysis.TokenFilterFactory.ForName(string, Dictionary{string, string})"/></param>
        /// <param name="params">the parameters to be passed to the factory. The map must be modifiable</param>
        public ConditionBuilder When(string name, Dictionary<string, string> @params)
        {
            Type clazz = TokenFilterFactory.LookupClass(name);
            if (typeof(ConditionalTokenFilterFactory).IsAssignableFrom(clazz) == false)
            {
                throw new ArgumentException("TokenFilterFactory " + name + " is not a ConditionalTokenFilterFactory");
            }

            return When((Type)clazz, @params);
        }

        /// <summary>
        /// <para>
        /// Add a <see cref="ConditionalTokenFilterFactory"/> to the analysis chain
        /// </para>
        /// <para>
        /// TokenFilters added by subsequent calls to <see cref="Lucene.Analysis.Custom.CustomAnalyzer.ConditionBuilder.AddTokenFilter(string, string[])"/> and related functions will only be used if the current token matches the
        /// condition. Consumers must call <see cref="Lucene.Analysis.Custom.CustomAnalyzer.ConditionBuilder.Endwhen()"/> to return to the normal
        /// tokenfilter chain once conditional filters have been added
        /// </para>
        /// </summary>
        /// <param name="factory">class that is used to create the ConditionalTokenFilter</param>
        /// <param name="params">the parameters to be passed to the factory</param>
        public ConditionBuilder When(Type factory, params string[] @params)
        {
            return When(factory, ParamsToMap(@params));
        }

        /// <summary>
        /// <para>
        /// Add a <see cref="ConditionalTokenFilterFactory"/> to the analysis chain
        /// </para>
        /// <para>
        /// TokenFilters added by subsequent calls to <see cref="Lucene.Analysis.Custom.CustomAnalyzer.ConditionBuilder.AddTokenFilter(string, string[])"/> and related functions will only be used if the current token matches the
        /// condition. Consumers must call <see cref="Lucene.Analysis.Custom.CustomAnalyzer.ConditionBuilder.Endwhen()"/> to return to the normal
        /// tokenfilter chain once conditional filters have been added
        /// </para>
        /// </summary>
        /// <param name="factory">class that is used to create the ConditionalTokenFilter</param>
        /// <param name="params">the parameters to be passed to the factory. The map must be modifiable</param>
        public ConditionBuilder When(Type factory, Dictionary<string, string> @params)
        {
            return When(NewFactoryClassInstance<ConditionalTokenFilterFactory>(factory, ApplyDefaultParams(@params)));
        }

        /// <summary>
        /// <para>
        /// Add a <see cref="ConditionalTokenFilterFactory"/> to the analysis chain
        /// </para>
        /// <para>
        /// TokenFilters added by subsequent calls to <see cref="Lucene.Analysis.Custom.CustomAnalyzer.ConditionBuilder.AddTokenFilter(string, string[])"/> and related functions will only be used if the current token matches the
        /// condition. Consumers must call <see cref="Lucene.Analysis.Custom.CustomAnalyzer.ConditionBuilder.Endwhen()"/> to return to the normal
        /// tokenfilter chain once conditional filters have been added
        /// </para>
        /// </summary>
        public ConditionBuilder When(ConditionalTokenFilterFactory factory)
        {
            return new ConditionBuilder(factory, this);
        }

        /// <summary>
        /// <para>
        /// Apply subsequent token filters if the current token's term matches a predicate
        /// </para>
        /// <para>
        /// This is the equivalent of:
        /// </para>
        /// <code>
        ///   when(new ConditionalTokenFilterFactory(Collections.emptyMap()) {
        ///      @Override
        ///      protected ConditionalTokenFilter create(TokenStream input, Function&lt;TokenStream, TokenStream&gt; inner) {
        ///        return new ConditionalTokenFilter(input, inner) {
        ///          CharTermAttribute termAtt = addAttribute(CharTermAttribute.class);
        ///          @Override
        ///          protected boolean shouldFilter() {
        ///            return predicate.test(termAtt);
        ///          }
        ///        };
        ///      }
        ///   });
        /// </code>
        /// </summary>
        public ConditionBuilder WhenTerm(Predicate<ICharSequence> predicate)
        {
            return new ConditionBuilder(new AnonymousConditionalTokenFilterFactory(Collections.EmptyMap<string, string>(), predicate), this);
        }

        private sealed class AnonymousConditionalTokenFilter : ConditionalTokenFilter
        {
            private readonly Predicate<ICharSequence> predicate;
            internal ICharTermAttribute termAtt;

            public AnonymousConditionalTokenFilter(TokenStream input, Func<TokenStream, TokenStream> inputFactory, Predicate<ICharSequence> predicate) : base(input, inputFactory)
            {
                termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
                this.predicate = predicate;
            }

            protected override bool ShouldFilter()
            {
                return predicate.Test(termAtt);
            }
        }

        private sealed class AnonymousConditionalTokenFilterFactory : ConditionalTokenFilterFactory
        {
            private readonly Predicate<ICharSequence> predicate;

            public AnonymousConditionalTokenFilterFactory(IDictionary<string, string> dictionary, Predicate<ICharSequence> predicate) : base(dictionary)
            {
                this.predicate = predicate;
            }

            protected override ConditionalTokenFilter Create(TokenStream input, Func<TokenStream, TokenStream> inner)
            {
                return new AnonymousConditionalTokenFilter(input, inner, predicate);
            }
        }

        /// <summary>
        /// Builds the analyzer.
        /// </summary>
        public CustomAnalyzer Build()
        {
            if (tokenizer.TryGet(out TokenizerFactory? check) == null)
            {
                throw new InvalidOperationException("You have to set at least a tokenizer.");
            }

            return new CustomAnalyzer(charFilters.ToArray(), tokenizer.TryGet<TokenizerFactory>(out _), tokenFilters.ToArray(), posIncGap.TryGet<int>(out _), offsetGap.TryGet<int>(out _));
        }

        internal Dictionary<string, string> ApplyDefaultParams(Dictionary<string, string> map)
        {
            Version v = defaultMatchVersion.TryGet(out Version dummy);
            if (v != null)
            {
                map.PutIfAbsent(AbstractAnalysisFactory.LUCENE_MATCH_VERSION_PARAM, v.ToString());
            }

            return map;
        }

        internal Dictionary<string, string> ParamsToMap(params string[] @params)
        {
            if (@params.Length % 2 != 0)
            {
                throw new ArgumentException("Key-value pairs expected, so the number of params must be even.");
            }

            // Plus 1 since applyDefaultParams will add a default param later.
            Dictionary<string, string> map = new Dictionary<string, string>(@params.Length / 2 + 1);
            for (int i = 0; i < @params.Length; i += 2)
            {
                Objects.RequireNonNull(@params[i], "Key of param may not be null.");
                map.Put(@params[i], @params[i + 1]);
            }

            return map;
        }

        internal T ApplyResourceLoader<T>(T factory)
        {
            if (factory is IResourceLoaderAware rla)
            {
                rla.Inform(loader);
            }

            return factory;
        }
    }

    /// <summary>
    /// Factory class for a <see cref="ConditionalTokenFilter"/>
    /// </summary>
    public class ConditionBuilder
    {
        private readonly IList<TokenFilterFactory> innerFilters = new List<TokenFilterFactory>();
        private readonly ConditionalTokenFilterFactory factory;
        private readonly BuilderClass parent;
        internal ConditionBuilder(ConditionalTokenFilterFactory factory, BuilderClass parent)
        {
            this.factory = factory;
            this.parent = parent;
        }

        /// <summary>
        /// Adds the given token filter.
        /// </summary>
        /// <param name="name">is used to look up the factory with <see cref="Lucene.Analysis.TokenFilterFactory.ForName(string, Dictionary{string, string})"/>. The list of possible names can be looked up with <see cref="Lucene.Analysis.TokenFilterFactory.AvailableTokenFilters()"/>.</param>
        /// <param name="params">the map of parameters to be passed to factory. The map must be modifiable.</param>
        public virtual ConditionBuilder AddTokenFilter(string name, Dictionary<string, string> @params)
        {
            innerFilters.Add(TokenFilterFactory.ForName(name, parent.ApplyDefaultParams(@params)));
            return this;
        }

        /// <summary>
        /// Adds the given token filter.
        /// </summary>
        /// <param name="name">is used to look up the factory with <see cref="Lucene.Analysis.TokenFilterFactory.ForName(string, Dictionary{string, string})"/>. The list of possible names can be looked up with <see cref="Lucene.Analysis.TokenFilterFactory.AvailableTokenFilters()"/>.</param>
        /// <param name="params">the map of parameters to be passed to factory. The map must be modifiable.</param>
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
            innerFilters.Add(NewFactoryClassInstance<TokenFilterFactory>(factory, parent.ApplyDefaultParams(@params)));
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
        public virtual BuilderClass Endwhen()
        {
            factory.SetInnerFilters(innerFilters);
            parent.ApplyResourceLoader(factory);
            parent.AddTokenFilter(factory);
            return parent;
        }
    }
}
