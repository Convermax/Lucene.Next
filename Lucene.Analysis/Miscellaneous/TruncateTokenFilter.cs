using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// A token filter for truncating the terms into a specific length (number of codepoints). Fixed
/// prefix truncation, as a stemming method, produces good results on Turkish language. It is
/// reported that F5, using first 5 characters, produced best results in <see href="https://doi.org/10.1002/asi.20750">Information Retrieval on Turkish Texts</see>
/// </para>
/// <para>
/// Since Lucene 10.5, the filter is able to correctly handle codepoints and truncates after the
/// given number of codepoints, no longer producing incomplete surrogate pairs. Use the modern
/// factory method <c>TruncateAfterCodePoints(TokenStream, int)</c> to enable this mode. Legacy
/// behaviour is still available with <c>TruncateAfterChars(TokenStream, int)</c>
/// </para>
/// </summary>
public sealed class TruncateTokenFilter : TokenFilter
{
    private readonly ICharTermAttribute termAttribute;
    private readonly IKeywordAttribute keywordAttr;
    private readonly int truncateAfter;
    private readonly bool useCodePoints;
    /// <summary>
    /// Returns a filter with a prefix of <c>nCodePoints</c>.
    /// </summary>
    public static TruncateTokenFilter TruncateAfterCodePoints(TokenStream input, int nCodePoints)
    {
        return new TruncateTokenFilter(input, nCodePoints, true);
    }

    /// <summary>
    /// Returns a filter with a prefix of <c>nChars</c> Java Characters. This may split surrogate
    /// pairs.
    /// </summary>
    public static TruncateTokenFilter TruncateAfterChars(TokenStream input, int nChars)
    {
        return new TruncateTokenFilter(input, nChars, false);
    }

    private TruncateTokenFilter(TokenStream input, int truncateAfter, bool useCodePoints) : base(input)
    {
        termAttribute = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        keywordAttr = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
        if (truncateAfter < 1)
        {
            throw new ArgumentException("truncateAfter parameter must be a positive number: " + truncateAfter);
        }

        this.truncateAfter = truncateAfter;
        this.useCodePoints = useCodePoints;
    }

    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
        {
            return false;
        }

        if (keywordAttr.IsKeyword())
        {
            return true;
        }

        int len = termAttribute.Length;
        if (len <= truncateAfter)
        {
            // the term is short enough, so we do not need to modify it
            // (works for both chars and codepoints)
            return true;
        }

        if (useCodePoints)
        {
            // code based on ICU4J's com.ibm.icu.text.UTF16#findOffsetFromCodePoint(...) implementation:
            char[] arr = termAttribute.Buffer;
            int ofs = 0, remaining = truncateAfter;
            while (ofs < len && remaining > 0)
            {
                if (char.IsHighSurrogate(arr[ofs++]) && ofs < len && char.IsLowSurrogate(arr[ofs]))
                {
                    ofs++;
                }

                remaining--;
            }

            // check if we actually reached the limit and set new length based on calculated offset:
            if (remaining == 0)
            {
                termAttribute.SetLength(ofs);
            }
        }
        else
        {
            termAttribute.SetLength(truncateAfter);
        }

        return true;
    }
}
