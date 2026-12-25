using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Snowball;
using Lucene.Analysis.Standard;
using Lucene.Analysis.Util;
using Lucene.Util;
using Snowball;

namespace Lucene.Analysis.Ca;

/// <summary>
/// <see cref="Lucene.Analysis.Analyzer"/> for Catalan.
/// </summary>
/// <remarks>Since: 3.1</remarks>
public sealed class CatalanAnalyzer : StopwordAnalyzerBase
{
    private readonly CharArraySet stemExclusionSet;
    /// <summary>
    /// File containing default Catalan stopwords.
    /// </summary>
    public static readonly string DefaultStopwordFile = "Lucene.Analysis.Ca.stopwords.txt";
    private static readonly CharArraySet DefaultArticles = CharArraySet.UnmodifiableSet(new CharArraySet(Arrays.AsList("d", "l", "m", "n", "s", "t"), true));
    /// <summary>
    /// Returns an unmodifiable instance of the default stop words set.
    /// </summary>
    /// <returns>default stop words set.</returns>
    public static CharArraySet GetDefaultStopSet()
    {
        return DefaultSetHolder.DefaultStopSet;
    }

    /// <summary>
    /// Atomically loads the DefaultStopSet in a lazy fashion once the outer class accesses the
    /// static final set the first time.;
    /// </summary>
    private class DefaultSetHolder
    {
        internal static readonly CharArraySet DefaultStopSet;
        static DefaultSetHolder()
        {
            try
            {
                DefaultStopSet = WordlistLoader.GetWordSet(IOUtils.RequireResourceNonNull(typeof(CatalanAnalyzer).GetResourceAsStream(DefaultStopwordFile), DefaultStopwordFile), "#");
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
    /// Builds an analyzer with the default stop words: <see cref="DefaultStopwordFile"/>.
    /// </summary>
    public CatalanAnalyzer() : this(DefaultSetHolder.DefaultStopSet)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words.
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public CatalanAnalyzer(CharArraySet stopwords) : this(stopwords, CharArraySet.EmptySet)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words. If a non-empty stem exclusion set is provided
    /// this analyzer will add a <see cref="SetKeywordMarkerFilter"/> before stemming.
    /// </summary>
    /// <param name="stopwords">a stopword set</param>
    /// <param name="stemExclusionSet">a set of terms not to be stemmed</param>
    public CatalanAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionSet) : base(stopwords)
    {
        this.stemExclusionSet = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclusionSet));
    }

    /// <summary>
    /// Creates a <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> which tokenizes all
    /// the text in the provided <see cref="TextReader"/>.
    /// </summary>
    /// <returns>A <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> built from an
    ///     <see cref="StandardTokenizer"/> filtered with <see cref="ElisionFilter"/>, <c>LowerCaseFilter</c>,
    ///     <c>StopFilter</c>, <see cref="SetKeywordMarkerFilter"/> if a stem exclusion set is provided and
    ///     <see cref="SnowballFilter"/>.</returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new ElisionFilter(source, DefaultArticles);
        result = new LowerCaseFilter(result);
        result = new StopFilter(result, stopwords);
        if (!stemExclusionSet.IsEmpty())
        {
            result = new SetKeywordMarkerFilter(result, stemExclusionSet);
        }

        result = new SnowballFilter(result, new CatalanStemmer());
        return new TokenStreamComponents(source, result);
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        TokenStream result = new ElisionFilter(@in, DefaultArticles);
        result = new LowerCaseFilter(result);
        return result;
    }
}
