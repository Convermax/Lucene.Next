using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.En;

public sealed class EnglishPossessiveFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;
    public EnglishPossessiveFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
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
