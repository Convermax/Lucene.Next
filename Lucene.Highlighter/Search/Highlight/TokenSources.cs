using Lucene.Analysis;
using Lucene.Index;

namespace Lucene.Search.Highlight;

/// <summary>
/// Convenience methods for obtaining a <see cref="TokenStream"/> for use with the <see cref="Highlighter"/> -
/// can obtain from term vectors with offsets and positions or from an Analyzer re-parsing the stored
/// content.
/// </summary>
/// <seealso cref="TokenStreamFromTermVector"/>
public class TokenSources
{
    private TokenSources()
    {
    }

    /// <summary>
    /// <para>
    /// Get a token stream from either un-inverting a term vector if possible, or by analyzing the
    /// text.
    /// </para>
    /// <para>
    /// WARNING: Don't call this if there is more than one value for this field. If there are, and
    /// if there are term vectors, then there is a single tokenstream with offsets suggesting all the
    /// field values were concatenated.
    /// </para>
    /// </summary>
    /// <param name="field">The field to either get term vectors from or to analyze the text from.</param>
    /// <param name="tvFields">from <see cref="TermVectors.Get(int)"/>. Possibly null. For performance, this
    ///     instance should be re-used for the same document (e.g. when highlighting multiple fields).</param>
    /// <param name="text">the text to analyze, failing term vector un-inversion</param>
    /// <param name="analyzer">the analyzer to analyze <c>text</c> with, failing term vector un-inversion</param>
    /// <param name="maxStartOffset">Terms with a startOffset greater than this aren't returned. Use -1 for no
    ///     limit. Suggest using <see cref="Highlighter.MaxDocCharsToAnalyze"/> - 1.</param>
    /// <returns>a token stream from either term vectors, or from analyzing the text. Never null.</returns>
    public static TokenStream GetTokenStream(string field, Fields tvFields, string text, Analyzer analyzer, int maxStartOffset)
    {
        TokenStream tokenStream = GetTermVectorTokenStreamOrNull(field, tvFields, maxStartOffset);
        if (tokenStream != null)
        {
            return tokenStream;
        }

        tokenStream = analyzer.GetTokenStream(field, text);
        if (maxStartOffset >= 0 && maxStartOffset < text.Length - 1)
        {
            tokenStream = new LimitTokenOffsetFilter(tokenStream, maxStartOffset);
        }

        return tokenStream;
    }

    /// <summary>
    /// Get a token stream by un-inverting the term vector. This method returns null if <c>tvFields</c> is null or if the field has no term vector, or if the term vector doesn't have
    /// offsets. Positions are recommended on the term vector but it isn't strictly required.
    /// </summary>
    /// <param name="field">The field to get term vectors from.</param>
    /// <param name="tvFields">from <see cref="TermVectors.Get(int)"/>. Possibly null. For performance, this
    ///     instance should be re-used for the same document (e.g. when highlighting multiple fields).</param>
    /// <param name="maxStartOffset">Terms with a startOffset greater than this aren't returned. Use -1 for no
    ///     limit. Suggest using <see cref="Highlighter.MaxDocCharsToAnalyze"/> - 1</param>
    /// <returns>a token stream from term vectors. Null if no term vectors with the right options.</returns>
    public static TokenStream GetTermVectorTokenStreamOrNull(string field, Fields tvFields, int maxStartOffset)
    {
        if (tvFields == null)
        {
            return null;
        }

        Terms tvTerms = tvFields.GetTerms(field);
        if (tvTerms == null || !tvTerms.HasOffsets)
        {
            return null;
        }

        return new TokenStreamFromTermVector(tvTerms, maxStartOffset);
    }
}
