using System.Globalization;
using Lucene.Analysis.TokenAttributes;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Analysis.Boost;

/// <summary>
/// <para>
/// Characters before the delimiter are the "token", those after are the boost.
/// </para>
/// <para>
/// For example, if the delimiter is '|', then for the string "foo|0.7", foo is the token and 0.7
/// is the boost.
/// </para>
/// <para>
/// Note make sure your Tokenizer doesn't split on the delimiter, or this won't work
/// </para>
/// </summary>
[IgnoreRandomChains(reason: "requires a special encoded token value, so it may fail with random data")]
public sealed class DelimitedBoostTokenFilter : TokenFilter
{
    private readonly char delimiter;
    private readonly ICharTermAttribute termAtt;
    private readonly IBoostAttribute boostAtt;
    public DelimitedBoostTokenFilter(TokenStream input, char delimiter) : base(input)
    {
        this.delimiter = delimiter;
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        boostAtt = AddAttribute<IBoostAttribute>(typeof(IBoostAttribute));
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
                    float boost = float.Parse(new string(buffer, i + 1, length - (i + 1)), CultureInfo.InvariantCulture);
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
