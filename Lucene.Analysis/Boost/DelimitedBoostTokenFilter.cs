using System.Globalization;
using Lucene.Analysis.TokenAttributes;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Analysis.Boost;

[IgnoreRandomChains(reason: "requires a special encoded token value, so it may fail with random data")]
public sealed class DelimitedBoostTokenFilter : TokenFilter
{
    private readonly char delimiter;
    private readonly CharTermAttribute termAtt;
    private readonly BoostAttribute boostAtt;
    public DelimitedBoostTokenFilter(TokenStream input, char delimiter) : base(input)
    {
        this.delimiter = delimiter;
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        boostAtt = AddAttribute<BoostAttribute>(typeof(BoostAttribute));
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
                    float boost = float.Parse(new string(buffer, i + 1, (length - (i + 1))), CultureInfo.InvariantCulture);
                    boostAtt.SetBoost(boost);
                    termAtt.SetLength(i);
                    return true;
                }
            }

            return true;
        }
        else
        {
            return false;
        }
    }
}
