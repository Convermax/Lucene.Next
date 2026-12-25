using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Trims leading and trailing whitespace from Tokens in the stream.
/// </summary>
public sealed class TrimFilter : TokenFilter
{
    private readonly ICharTermAttribute termAtt;
    /// <summary>
    /// Create a new <see cref="Lucene.Analysis.Miscellaneous.TrimFilter"/>.
    /// </summary>
    /// <param name="in">the stream to consume</param>
    public TrimFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
            return false;
        char[] termBuffer = termAtt.Buffer;
        int len = termAtt.Length;
        // TODO: Is this the right behavior or should we return false?  Currently, "  ", returns true,
        // so I think this should
        // also return true
        if (len == 0)
        {
            return true;
        }

        int start = 0;
        int end = 0;
        // eat the first characters
        for (start = 0; start < len && char.IsWhiteSpace(termBuffer[start]); start++)
        {
        }

        // eat the end characters
        for (end = len; end >= start && char.IsWhiteSpace(termBuffer[end - 1]); end--)
        {
        }

        if (start > 0 || end < len)
        {
            if (start < end)
            {
                termAtt.CopyBuffer(termBuffer, start, end - start);
            }
            else
            {
                termAtt.SetEmpty();
            }
        }

        return true;
    }
}
