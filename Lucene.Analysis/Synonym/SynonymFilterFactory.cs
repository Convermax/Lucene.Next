using System.Text;
using Lucene.Analysis.Core;
using Lucene.Util;

namespace Lucene.Analysis.Synonym;

/// <summary>
/// <para>
/// Factory for <see cref="SynonymFilter"/>.
/// </para>
/// <code>
/// &lt;fieldType name="text_synonym" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.SynonymFilterFactory" synonyms="synonyms.txt"
///             format="solr" ignoreCase="false" expand="true"
///             tokenizerFactory="solr.WhitespaceTokenizerFactory"
///             [optional tokenizer factory parameters]/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// <para>
/// An optional param name prefix of "tokenizerFactory." may be used for any init params that the
/// SynonymFilterFactory needs to pass to the specified TokenizerFactory. If the TokenizerFactory
/// expects an init parameters with the same name as an init param used by the SynonymFilterFactory,
/// the prefix is mandatory.
/// </para>
/// <para>
/// The optional <c>format</c> parameter controls how the synonyms will be parsed: It supports
/// the short names of <c>solr</c> for <see cref="SolrSynonymParser"/> and <c>wordnet</c> for and <see cref="WordnetSynonymParser"/>, or your own <c>SynonymMap.Parser</c> class name. The default is <c>solr</c>. A custom <see cref="Lucene.Analysis.Synonym.SynonymMap.Parser"/> is expected to have a constructor taking:
/// </para>
/// <list type="bullet">
/// <item><description><c>boolean dedup</c> - true if duplicates should be ignored, false otherwise</description></item>
/// <item><description><c>boolean expand</c> - true if conflation groups should be expanded, false if they
///       are one-directional</description></item>
/// <item><description><c><see cref="Lucene.Analysis.Analyzer"/> analyzer</c> - an analyzer used for each raw synonym</description></item>
/// </list>
/// </summary>
/// <remarks>
/// <para>Deprecated: Use <see cref="SynonymGraphFilterFactory"/> instead, but be sure to also use <see cref="FlattenGraphFilterFactory"/> at index time (not at search time) as well.</para>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
/// <seealso cref="SolrSynonymParser">SolrSynonymParser: default format</seealso>
[Obsolete("Obsolete")]
public class SynonymFilterFactory : TokenFilterFactory, IResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "synonym";
    private readonly bool ignoreCase;
    private readonly string tokenizerFactory;
    private readonly string synonyms;
    private readonly string format;
    private readonly bool expand;
    private readonly string analyzerName;
    private readonly Dictionary<string, string> tokArgs = new Dictionary<string, string>();
    private SynonymMap map;
    public SynonymFilterFactory(Dictionary<string, string> args) : base(args)
    {
        ignoreCase = GetBoolean(args, "ignoreCase", false);
        synonyms = Require(args, "synonyms");
        format = Get(args, "format");
        expand = GetBoolean(args, "expand", true);
        analyzerName = Get(args, "analyzer");
        tokenizerFactory = Get(args, "tokenizerFactory");
        if (analyzerName != null && tokenizerFactory != null)
        {
            throw new ArgumentException("Analyzer and TokenizerFactory can't be specified both: " + analyzerName + " and " + tokenizerFactory);
        }

        if (tokenizerFactory != null)
        {
            tokArgs.Put("luceneMatchVersion", GetLuceneMatchVersion().ToString());
            for (IEnumerator<string> itr = args.KeySet().GetEnumerator(); itr.MoveNext();)
            {
                string key = itr.Current;
                tokArgs.Put(key.ReplaceAll("^tokenizerFactory\\.", ""), args[key]);
                //itr.Remove();
            }
            args.Clear();
        }

        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SynonymFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        // if the fst is null, it means there's actually no synonyms... just return the original stream
        // as there is nothing to do here.
        return map.fst == null ? input : new SynonymFilter(input, map, ignoreCase);
    }

    public virtual void Inform(IResourceLoader loader)
    {
        TokenizerFactory factory = tokenizerFactory == null ? null : LoadTokenizerFactory(loader, tokenizerFactory);
        Analyzer analyzer;
        if (analyzerName != null)
        {
            analyzer = LoadAnalyzer(loader, analyzerName);
        }
        else
        {
            analyzer = new AnonymousAnalyzer(this, factory);
        }

        try
        {
            using (Analyzer a = analyzer)
            {
                string formatClass = format;
                if (format == null || format.Equals("solr"))
                {
                    formatClass = typeof(SolrSynonymParser).GetName();
                }
                else if (format.Equals("wordnet"))
                {
                    formatClass = typeof(WordnetSynonymParser).GetName();
                }

                // TODO: expose dedup as a parameter?
                map = LoadSynonyms(loader, formatClass, true, a);
            }
        }
        catch (ParseException e)
        {
            throw new IOException("Error parsing synonyms file:", e);
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = factory == null ? new WhitespaceTokenizer() : factory.Create();
            TokenStream stream = this.pclass.ignoreCase ? new LowerCaseFilter(tokenizer) : tokenizer;
            return new TokenStreamComponents(tokenizer, stream);
        }

        private readonly SynonymFilterFactory pclass;
        private readonly TokenizerFactory factory;
        public AnonymousAnalyzer(SynonymFilterFactory pclass, TokenizerFactory factory)
        {
            this.pclass = pclass;
            this.factory = factory;
        }
    }

    /// <summary>
    /// Load synonyms with the given <see cref="Lucene.Analysis.Synonym.SynonymMap.Parser"/> class.
    /// </summary>
    protected virtual SynonymMap LoadSynonyms(IResourceLoader loader, string cname, bool dedup, Analyzer analyzer)
    {
        Encoding decoder = Encoding.GetEncoding(Encoding.UTF8.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        SynonymMap.Parser parser;
        Type clazz = loader.FindClass<SynonymMap.Parser>(cname, typeof(SynonymMap.Parser));
        try
        {
            parser = clazz.GetConstructor(typeof(bool), typeof(bool), typeof(Analyzer)).NewInstance<SynonymMap.Parser>(dedup, expand, analyzer);
        }
        catch (Exception e)
        {
            throw new Exception(nameof(Exception), e);
        }

        IList<string> files = SplitFileNames(synonyms);
        foreach (string file in files)
        {
            //decoder.Reset();
            using (TextReader isr = new StreamReader(loader.OpenResource(file), decoder))
            {
                parser.Parse(isr);
            }
        }

        return parser.Build();
    }

    // (there are no tests for this functionality)
    private TokenizerFactory LoadTokenizerFactory(IResourceLoader loader, string cname)
    {
        Type clazz = loader.FindClass<TokenizerFactory>(cname, typeof(TokenizerFactory));
        try
        {
            TokenizerFactory tokFactory = clazz.GetConstructor(typeof(Dictionary<string, string>)).NewInstance<TokenizerFactory>(tokArgs);
            if (tokFactory is IResourceLoaderAware rla)
            {
                rla.Inform(loader);
            }

            return tokFactory;
        }
        catch (Exception e)
        {
            throw new Exception(nameof(Exception), e);
        }
    }

    private Analyzer LoadAnalyzer(IResourceLoader loader, string cname)
    {
        Type clazz = loader.FindClass<Analyzer>(cname, typeof(Analyzer));
        try
        {
            Analyzer analyzer = clazz.GetConstructor().NewInstance<Analyzer>();
            if (analyzer is IResourceLoaderAware rla)
            {
                rla.Inform(loader);
            }

            return analyzer;
        }
        catch (Exception e)
        {
            throw new Exception(nameof(Exception), e);
        }
    }
}
