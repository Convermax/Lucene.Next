using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Classic;

/// <summary>
/// Normalizes tokens extracted with <see cref="ClassicTokenizer"/>.
/// </summary>
public class ClassicFilter : TokenFilter
{
    /// <summary>
    /// Construct filtering <i>in</i>.
    /// </summary>
    public ClassicFilter(TokenStream @in) : base(@in)
    {
        typeAtt = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
    }

    private static readonly string ApostropheType = ClassicTokenizer.TokenTypes[ClassicTokenizer.Apostrophe];
    private static readonly string AcronymType = ClassicTokenizer.TokenTypes[ClassicTokenizer.Acronym];
    // this filters uses attribute type
    private readonly ITypeAttribute typeAtt;
    private readonly ICharTermAttribute termAtt;
    /// <summary>
    /// <para>
    /// Returns the next token in the stream, or null at EOS.
    /// </para>
    /// <para>
    /// Removes <c>'s</c> from the end of words.
    /// </para>
    /// <para>
    /// Removes dots from acronyms.
    /// </para>
    /// </summary>
    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
        {
            return false;
        }

        char[] buffer = termAtt.Buffer;
        int bufferLength = termAtt.Length;
        string type = typeAtt.Type();
        // remove 's
        if (type == ApostropheType && bufferLength >= 2 && buffer[bufferLength - 2] == '\'' && (buffer[bufferLength - 1] == 's' || buffer[bufferLength - 1] == 'S'))
        {
            // Strip last 2 characters off
            termAtt.SetLength(bufferLength - 2);
        }
        else if (type == AcronymType)
        {
            // remove dots
            int upto = 0;
            for (int i = 0; i < bufferLength; i++)
            {
                char c = buffer[i];
                if (c != '.')
                    buffer[upto++] = c;
            }

            termAtt.SetLength(upto);
        }

        return true;
    }
}
