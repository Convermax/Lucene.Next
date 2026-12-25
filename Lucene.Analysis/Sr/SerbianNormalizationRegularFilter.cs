using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Sr;

/// <summary>
/// <para>
/// Normalizes Serbian Cyrillic to Latin.
/// </para>
/// <para>
/// Note that it expects lowercased input.
/// </para>
/// </summary>
public sealed class SerbianNormalizationRegularFilter : TokenFilter
{
    private readonly ICharTermAttribute termAtt;
    public SerbianNormalizationRegularFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            char[] buffer = termAtt.Buffer;
            int length = termAtt.Length;
            for (int i = 0; i < length; i++)
            {
                char c = buffer[i];
                switch (c)
                {
                    case 'а':
                        buffer[i] = 'a';
                        break;
                    case 'б':
                        buffer[i] = 'b';
                        break;
                    case 'в':
                        buffer[i] = 'v';
                        break;
                    case 'г':
                        buffer[i] = 'g';
                        break;
                    case 'д':
                        buffer[i] = 'd';
                        break;
                    case 'ђ':
                        buffer[i] = 'đ';
                        break;
                    case 'е':
                        buffer[i] = 'e';
                        break;
                    case 'ж':
                        buffer[i] = 'ž';
                        break;
                    case 'з':
                        buffer[i] = 'z';
                        break;
                    case 'и':
                        buffer[i] = 'i';
                        break;
                    case 'ј':
                        buffer[i] = 'j';
                        break;
                    case 'к':
                        buffer[i] = 'k';
                        break;
                    case 'л':
                        buffer[i] = 'l';
                        break;
                    case 'љ':
                        buffer = termAtt.ResizeBuffer(1 + length);
                        if (i < length)
                        {
                            Array.Copy(buffer, i, buffer, i + 1, length - i);
                        }

                        buffer[i] = 'l';
                        buffer[++i] = 'j';
                        length++;
                        break;
                    case 'м':
                        buffer[i] = 'm';
                        break;
                    case 'н':
                        buffer[i] = 'n';
                        break;
                    case 'њ':
                        buffer = termAtt.ResizeBuffer(1 + length);
                        if (i < length)
                        {
                            Array.Copy(buffer, i, buffer, i + 1, length - i);
                        }

                        buffer[i] = 'n';
                        buffer[++i] = 'j';
                        length++;
                        break;
                    case 'о':
                        buffer[i] = 'o';
                        break;
                    case 'п':
                        buffer[i] = 'p';
                        break;
                    case 'р':
                        buffer[i] = 'r';
                        break;
                    case 'с':
                        buffer[i] = 's';
                        break;
                    case 'т':
                        buffer[i] = 't';
                        break;
                    case 'ћ':
                        buffer[i] = 'ć';
                        break;
                    case 'у':
                        buffer[i] = 'u';
                        break;
                    case 'ф':
                        buffer[i] = 'f';
                        break;
                    case 'х':
                        buffer[i] = 'h';
                        break;
                    case 'ц':
                        buffer[i] = 'c';
                        break;
                    case 'ч':
                        buffer[i] = 'č';
                        break;
                    case 'џ':
                        buffer = termAtt.ResizeBuffer(1 + length);
                        if (i < length)
                        {
                            Array.Copy(buffer, i, buffer, i + 1, length - i);
                        }

                        buffer[i] = 'd';
                        buffer[++i] = 'ž';
                        length++;
                        break;
                    case 'ш':
                        buffer[i] = 'š';
                        break;
                    default:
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
