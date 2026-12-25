using Lucene.Analysis.TokenAttributes;
using Lucene.Analysis.Util;

namespace Lucene.Analysis.De;

/// <summary>
/// Normalizes German characters according to the heuristics of the <see href="https://snowballstem.org/algorithms/german/stemmer.html">German snowball algorithm</see>. It
/// allows for the fact that ä, ö and ü are sometimes written as ae, oe and ue.
///
/// <list type="bullet">
/// <item><description>'ß' is replaced by 'ss'</description></item>
/// <item><description>'ä', 'ö', 'ü' are replaced by 'a', 'o', 'u', respectively.</description></item>
/// <item><description>'ae' and 'oe' are replaced by 'a', and 'o', respectively.</description></item>
/// <item><description>'ue' is replaced by 'u', when not following a vowel or q.</description></item>
/// </list>
///
/// This is useful if you want this normalization without using the German stemmer, or perhaps no
/// stemming at all.
/// </summary>
public sealed class GermanNormalizationFilter : TokenFilter
{
    // FSM with 3 states:
    private static readonly int N = 0;
    /* ordinary state */
    private static readonly int V = 1;
    /* stops 'u' from entering umlaut state */
    private static readonly int U = 2;
    private readonly ICharTermAttribute termAtt;
    public GermanNormalizationFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            int state = N;
            char[] buffer = termAtt.Buffer;
            int length = termAtt.Length;
            for (int i = 0; i < length; i++)
            {
                char c = buffer[i];
                switch (c)
                {
                    case 'a':
                    case 'o':
                        state = U;
                        break;
                    case 'u':
                        state = (state == N) ? U : V;
                        break;
                    case 'e':
                        if (state == U)
                            length = StemmerUtil.Delete(buffer, i--, length);
                        state = V;
                        break;
                    case 'i':
                    case 'q':
                    case 'y':
                        state = V;
                        break;
                    case 'ä':
                        buffer[i] = 'a';
                        state = V;
                        break;
                    case 'ö':
                        buffer[i] = 'o';
                        state = V;
                        break;
                    case 'ü':
                        buffer[i] = 'u';
                        state = V;
                        break;
                    case 'ß':
                        buffer[i++] = 's';
                        buffer = termAtt.ResizeBuffer(1 + length);
                        if (i < length)
                            Array.Copy(buffer, i, buffer, i + 1, length - i);
                        buffer[i] = 's';
                        length++;
                        state = N;
                        break;
                    default:
                        state = N;
                        break;
                }
            }

            termAtt.SetLength(length);
            return true;
        }
        else
        {
            return false;
        }
    }
}
