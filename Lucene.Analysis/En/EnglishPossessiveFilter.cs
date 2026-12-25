using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.En;

/// <summary>
/// TokenFilter that removes possessives (trailing 's) from words.
/// </summary>
public sealed class EnglishPossessiveFilter : TokenFilter
{
    private readonly ICharTermAttribute termAtt;
    public EnglishPossessiveFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
        {
            return false;
        }

        char[] buffer = termAtt.Buffer;
        int bufferLength = termAtt.Length;
        if (bufferLength >= 2 && (buffer[bufferLength - 2] == '\'' || buffer[bufferLength - 2] == '’' || buffer[bufferLength - 2] == '＇') && (buffer[bufferLength - 1] == 's' || buffer[bufferLength - 1] == 'S'))
        {
            // Strip last 2 characters off
            termAtt.SetLength(bufferLength - 2);
        }

        return true;
    }
}
