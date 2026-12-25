using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Snowball;
using Lucene.Analysis.Standard;
using Lucene.Util;
using Snowball;

namespace Lucene.Analysis.Lt;

/// <summary>
/// <see cref="Lucene.Analysis.Analyzer"/> for Lithuanian.
/// </summary>
/// <remarks>Since: 5.3.0</remarks>
public sealed class LithuanianAnalyzer : StopwordAnalyzerBase
{
    private readonly CharArraySet stemExclusionSet;
    /// <summary>
    /// File containing default Lithuanian stopwords.
    /// </summary>
    public static readonly string DefaultStopwordFile = "Lucene.Analysis.Lt.stopwords.txt";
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
                DefaultStopSet = WordlistLoader.GetWordSet(IOUtils.RequireResourceNonNull(typeof(LithuanianAnalyzer).GetResourceAsStream(DefaultStopwordFile), DefaultStopwordFile), "#");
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
    public LithuanianAnalyzer() : this(DefaultSetHolder.DefaultStopSet)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words.
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public LithuanianAnalyzer(CharArraySet stopwords) : this(stopwords, CharArraySet.EmptySet)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words. If a non-empty stem exclusion set is provided
    /// this analyzer will add a <see cref="SetKeywordMarkerFilter"/> before stemming.
    /// </summary>
    /// <param name="stopwords">a stopword set</param>
    /// <param name="stemExclusionSet">a set of terms not to be stemmed</param>
    public LithuanianAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionSet) : base(stopwords)
    {
        this.stemExclusionSet = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclusionSet));
    }

    /// <summary>
    /// Creates a <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> which tokenizes all
    /// the text in the provided <see cref="TextReader"/>.
    /// </summary>
    /// <returns>A <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> built from an
    ///     <see cref="StandardTokenizer"/> filtered with <c>LowerCaseFilter</c>, <c>StopFilter</c>, <see cref="SetKeywordMarkerFilter"/> if a stem exclusion set is provided and <see cref="SnowballFilter"/>.</returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new LowerCaseFilter(source);
        result = new StopFilter(result, stopwords);
        if (!stemExclusionSet.IsEmpty())
            result = new SetKeywordMarkerFilter(result, stemExclusionSet);
        result = new SnowballFilter(result, new LithuanianStemmer());
        return new TokenStreamComponents(source, result);
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return new LowerCaseFilter(@in);
    }
}
