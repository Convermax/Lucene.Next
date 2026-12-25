using System.Text;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Filter outputs a single token which is a concatenation of the sorted and de-duplicated set of
/// input tokens. This can be useful for clustering/linking use cases.
/// </summary>
public class FingerprintFilter : TokenFilter
{
    public static readonly int DEFAULT_MAX_OUTPUT_TOKEN_SIZE = 1024;
    public static readonly char DEFAULT_SEPARATOR = ' ';
    private readonly ICharTermAttribute termAttribute;
    private readonly IOffsetAttribute offsetAtt;
    private readonly IPositionIncrementAttribute posIncrAtt;
    private readonly IPositionLengthAttribute posLenAtt;
    private readonly ITypeAttribute typeAtt;
    private CharArraySet uniqueTerms = null;
    private readonly int maxOutputTokenSize;
    private AttributeSource.State finalState;
    private readonly char separator;
    private bool inputEnded = false;
    /// <summary>
    /// Create a new FingerprintFilter with default settings
    /// </summary>
    public FingerprintFilter(TokenStream input) : this(input, DEFAULT_MAX_OUTPUT_TOKEN_SIZE, DEFAULT_SEPARATOR)
    {
    }

    /// <summary>
    /// Create a new FingerprintFilter with control over all settings
    /// </summary>
    /// <param name = "input">the source of tokens to be summarized into a single token</param>
    /// <param name = "maxOutputTokenSize">the maximum length of the summarized output token. If exceeded, no
    ///     output token is emitted</param>
    /// <param name = "separator">the character used to separate tokens combined into the single output token</param>
    public FingerprintFilter(TokenStream input, int maxOutputTokenSize, char separator) : base(input)
    {
        termAttribute = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        posIncrAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        posLenAtt = AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute));
        typeAtt = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        this.maxOutputTokenSize = maxOutputTokenSize;
        this.separator = separator;
    }

    public override bool IncrementToken()
    {
        if (inputEnded)
        {
            return false;
        }

        bool result = BuildSingleOutputToken();
        finalState = CaptureState();
        return result;
    }

    /// <summary>
    /// Gathers all tokens from input, de-duplicates, sorts then concatenates.
    /// </summary>
    /// <returns>false for end of stream; true otherwise</returns>
    private bool BuildSingleOutputToken()
    {
        inputEnded = false;
        char[] clonedLastTerm = null;
        uniqueTerms = new CharArraySet(8, false);
        int outputTokenSize = 0;
        while (input.IncrementToken())
        {
            if (outputTokenSize > maxOutputTokenSize)
            {
                continue;
            }

            char[] term = termAttribute.Buffer;
            int length = termAttribute.Length;
            if (!uniqueTerms.Contains(term, 0, length))
            {
                // clone the term, and add to the set of seen terms.
                clonedLastTerm = new char[length];
                Array.Copy(term, 0, clonedLastTerm, 0, length);
                if (uniqueTerms.Count() > 0)
                {
                    // Add 1 for the separator char we will output
                    outputTokenSize++;
                }

                uniqueTerms.Add(clonedLastTerm);
                outputTokenSize += length;
            }
        }

        // Force end-of-stream operations to get the final state.
        input.End();
        inputEnded = true;
        // Gathering complete - now output exactly zero or one token:
        // Set the attributes for the single output token
        offsetAtt.SetOffset(0, offsetAtt.EndOffset());
        posLenAtt.SetPositionLength(1);
        posIncrAtt.SetPositionIncrement(1);
        typeAtt.SetType("fingerprint");
        // No tokens gathered - no output
        if (uniqueTerms.Count() < 1)
        {
            termAttribute.SetEmpty();
            return false;
        }

        // Tokens gathered are too large - no output
        if (outputTokenSize > maxOutputTokenSize)
        {
            termAttribute.SetEmpty();
            uniqueTerms.Clear();
            return false;
        }

        // Special case - faster option when we have a single token
        if (uniqueTerms.Count() == 1)
        {
            termAttribute.SetEmpty().Append(new string(clonedLastTerm));
            uniqueTerms.Clear();
            return true;
        }

        // Sort the set of deduplicated tokens and combine
        object[] items = uniqueTerms.ToArray();
        Arrays.Sort(items, WrapperUtils.Create<object>((o1, o2) =>
        {
            char[] v1 = (char[])o1;
            char[] v2 = (char[])o2;
            int len1 = v1.Length;
            int len2 = v2.Length;
            int lim = Math.Min(len1, len2);
            int k = 0;
            while (k < lim)
            {
                char c1 = v1[k];
                char c2 = v2[k];
                if (c1 != c2)
                {
                    return c1 - c2;
                }

                k++;
            }

            return len1 - len2;
        }));
        // TODO lets append directly to termAttribute?
        StringBuilder sb = new StringBuilder();
        foreach (object item in items)
        {
            if (sb.Length >= 1)
            {
                sb.Append(separator);
            }

            sb.Append((char[])item);
        }

        termAttribute.SetEmpty().Append(sb);
        uniqueTerms.Clear();
        return true;
    }

    public override void End()
    {
        if (!inputEnded)
        {
            // Rare case - If an IOException occurs while performing buildSingleOutputToken
            // we may not have called input.end() already
            input.End();
            inputEnded = true;
        }

        if (finalState != null)
        {
            RestoreState(finalState);
        }
    }

    public override void Reset()
    {
        base.Reset();
        inputEnded = false;
        uniqueTerms = null;
    }
}
