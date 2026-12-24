using Lucene.Analysis.Tokenattributes;
using Lucene.Util;

namespace Lucene.Analysis.Miscellaneous;

[IgnoreRandomChains(reason: "requires a special encoded token value, so it may fail with random data")]
public sealed class DelimitedTermFrequencyTokenFilter : TokenFilter
{
    public static readonly char DEFAULT_DELIMITER = '|';
    private readonly char delimiter;
    private readonly CharTermAttribute termAtt;
    private readonly TermFrequencyAttribute tfAtt;
    public DelimitedTermFrequencyTokenFilter(TokenStream input) : this(input, DEFAULT_DELIMITER)
    {
    }

    public DelimitedTermFrequencyTokenFilter(TokenStream input, char delimiter) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        tfAtt = AddAttribute<TermFrequencyAttribute>(typeof(TermFrequencyAttribute));
        this.delimiter = delimiter;
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            char[] buffer = termAtt.Buffer;
            int length = termAtt.Length;
            for (int i = 0; i < length; i++)
            {
                if (buffer[i] == delimiter)
                {
                    // simply set a new length
                    termAtt.SetLength(i);
                    i++;
                    tfAtt.SetTermFrequency(ArrayUtil.ParseInt(buffer, i, length - i));
                    return true;
                }
            }

            return true;
        }

        return false;
    }
}
