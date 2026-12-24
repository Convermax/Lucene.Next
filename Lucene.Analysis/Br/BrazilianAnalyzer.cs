using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Standard;
using Lucene.Util;

namespace Lucene.Analysis.Br;

/// <summary>
/// <para>
/// <see cref="Lucene.Analysis.Analyzer"/> for Brazilian Portuguese language.
/// </para>
/// <para>
/// Supports an external list of stopwords (words that will not be indexed at all) and an external
/// list of exclusions (words that will not be stemmed, but indexed).
/// </para>
/// <para>
/// <b>NOTE</b>: This class uses the same <c>Lucene.Util.Version</c> dependent
/// settings as <see cref="StandardAnalyzer"/>.
/// </para>
/// </summary>
/// <remarks>Since: 3.1</remarks>
public sealed class BrazilianAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// File containing default Brazilian Portuguese stopwords.
    /// </summary>
    public static readonly string DEFAULT_STOPWORD_FILE = "Lucene.Analysis.Br.stopwords.txt";
    /// <summary>
    /// Returns an unmodifiable instance of the default stop-words set.
    /// </summary>
    /// <returns>an unmodifiable instance of the default stop-words set.</returns>
    public static CharArraySet GetDefaultStopSet()
    {
        return DefaultSetHolder.DEFAULT_STOP_SET;
    }

    private class DefaultSetHolder
    {
        internal static readonly CharArraySet DEFAULT_STOP_SET;
        static DefaultSetHolder()
        {
            try
            {
                DEFAULT_STOP_SET = WordlistLoader.GetWordSet(IOUtils.RequireResourceNonNull(typeof(BrazilianAnalyzer).GetResourceAsStream(DEFAULT_STOPWORD_FILE), DEFAULT_STOPWORD_FILE), "#");
            }
            catch (IOException ex)
            {
                // default set should always be present as it is part of the
                // distribution (JAR)
                throw new IOException("Unable to load default stopword set", ex);
            }
        }
    }

    /// <summary>
    /// Contains words that should be indexed but not stemmed.
    /// </summary>
    private CharArraySet excltable = CharArraySet.EMPTY_SET;
    /// <summary>
    /// Builds an analyzer with the default stop words (<see cref="GetDefaultStopSet()"/>).
    /// </summary>
    public BrazilianAnalyzer() : this(DefaultSetHolder.DEFAULT_STOP_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public BrazilianAnalyzer(CharArraySet stopwords) : base(stopwords)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words and stemming exclusion words
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public BrazilianAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionSet) : this(stopwords)
    {
        excltable = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclusionSet));
    }

    /// <summary>
    /// Creates <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> used to tokenize all
    /// the text in the provided <see cref="TextReader"/>.
    /// </summary>
    /// <returns><c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> built from a <see cref="StandardTokenizer"/> filtered with <c>LowerCaseFilter</c>, <c>StopFilter</c>, and <see cref="BrazilianStemFilter"/>.</returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new LowerCaseFilter(source);
        result = new StopFilter(result, stopwords);
        if (excltable != null && !excltable.IsEmpty())
            result = new SetKeywordMarkerFilter(result, excltable);
        return new TokenStreamComponents(source, new BrazilianStemFilter(result));
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return new LowerCaseFilter(@in);
    }
}
