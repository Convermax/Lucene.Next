using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Tr;

public sealed class ApostropheFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;
    public ApostropheFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
            return false;
        char[] buffer = termAtt.Buffer;
        int length = termAtt.Length;
        for (int i = 0; i < length; i++)
            if (buffer[i] == '\'' || buffer[i] == '’')
            {
                termAtt.SetLength(i);
                return true;
            }

        return true;
    }
}
