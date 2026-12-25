using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// Characters before the delimiter are the "token", the textual integer after is the term frequency.
/// To use this <c>TokenFilter</c> the field must be indexed with <see cref="Lucene.Index.IndexOptions.DOCS_AND_FREQS"/> but no positions or offsets.
/// </para>
/// <para>
/// For example, if the delimiter is '|', then for the string "foo|5", "foo" is the token and "5"
/// is a term frequency. If there is no delimiter, the TokenFilter does not modify the term
/// frequency.
/// </para>
/// <para>
/// Note make sure your Tokenizer doesn't split on the delimiter, or this won't work
/// </para>
/// </summary>
[IgnoreRandomChains(reason: "requires a special encoded token value, so it may fail with random data")]
public sealed class DelimitedTermFrequencyTokenFilter : TokenFilter
{
    public static readonly char DEFAULT_DELIMITER = '|';
    private readonly char delimiter;
    private readonly ICharTermAttribute termAtt;
    private readonly ITermFrequencyAttribute tfAtt;
    public DelimitedTermFrequencyTokenFilter(TokenStream input) : this(input, DEFAULT_DELIMITER)
    {
    }

    public DelimitedTermFrequencyTokenFilter(TokenStream input, char delimiter) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        tfAtt = AddAttribute<ITermFrequencyAttribute>(typeof(ITermFrequencyAttribute));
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
