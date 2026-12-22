using Lucene.Analysis;
using Lucene.Analysis.Core;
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

namespace Lucene.Analysis.Synonym;
[Obsolete("Obsolete")]
public class SynonymFilterFactory : TokenFilterFactory, ResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "synonym";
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
            throw new ArgumentException("Unknown parameters: " + args);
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

    public virtual void Inform(ResourceLoader loader)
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
            throw new System.IO.IOException("Error parsing synonyms file:", e);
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
    /// Load synonyms with the given {@link SynonymMap.Parser} class.
    /// </summary>
    protected virtual SynonymMap LoadSynonyms(ResourceLoader loader, string cname, bool dedup, Analyzer analyzer)
    {
        Encoding decoder = Encoding.GetEncoding(Encoding.UTF8.CodePage,  EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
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
            using (System.IO.TextReader isr = new System.IO.StreamReader(loader.OpenResource(file), decoder))
            {
                parser.Parse(isr);
            }
        }

        return parser.Build();
    }

    // (there are no tests for this functionality)
    private TokenizerFactory LoadTokenizerFactory(ResourceLoader loader, string cname)
    {
        Type clazz = loader.FindClass<TokenizerFactory>(cname, typeof(TokenizerFactory));
        try
        {
            TokenizerFactory tokFactory = clazz.GetConstructor(typeof(Dictionary<string, string>)).NewInstance<TokenizerFactory>(tokArgs);
            if (tokFactory is ResourceLoaderAware rla)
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

    private Analyzer LoadAnalyzer(ResourceLoader loader, string cname)
    {
        Type clazz = loader.FindClass<Analyzer>(cname, typeof(Analyzer));
        try
        {
            Analyzer analyzer = clazz.GetConstructor().NewInstance<Analyzer>();
            if (analyzer is ResourceLoaderAware rla)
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