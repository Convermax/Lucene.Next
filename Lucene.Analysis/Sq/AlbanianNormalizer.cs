using System.Text;
using Lucene.Analysis.Util;
using Lucene.Util;

namespace Lucene.Analysis.Sq;

/// <summary>
/// Normalizer for Albanian.
/// </summary>
public class AlbanianNormalizer
{
    /// <summary>The words that keep their c: cwords.txt, next to this class.</summary>
    public static readonly string KEEP_C_FILE = "cwords.txt";

    private static readonly CharArraySet KEEP_C_WORDS;
    private static readonly CharArraySet KEEP_C_PREFIXES;

    static AlbanianNormalizer()
    {
        CharArraySet words = new CharArraySet(16, false);
        CharArraySet prefixes = new CharArraySet(256, false);
        try
        {
            using StreamReader reader = new StreamReader(
                IOUtils.RequireResourceNonNull(
                    typeof(AlbanianNormalizer).GetResourceAsStream(KEEP_C_FILE),
                    KEEP_C_FILE),
                Encoding.UTF8);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                line = line.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }
                if (line.EndsWith("*", StringComparison.Ordinal))
                {
                    prefixes.Add(line.Substring(0, line.Length - 1));
                }
                else
                {
                    words.Add(line);
                }
            }
        }
        catch (IOException e)
        {
            throw new IOException("Unable to load " + KEEP_C_FILE, e);
        }
        KEEP_C_WORDS = CharArraySet.UnmodifiableSet(words);
        KEEP_C_PREFIXES = CharArraySet.UnmodifiableSet(prefixes);
    }

    /// <summary>
    /// Whether the word really has a c (cili, caktuar, kec) and keeps it: it is, lowercased and with ë
    /// read as e, one of the words in <see cref="KEEP_C_FILE"/> or starts with one of its prefixes.
    /// </summary>
    internal static bool KeepsC(char[] s, int len)
    {
        int first = -1;
        for (int i = 0; i < len; i++)
        {
            if (s[i] == 'c' || s[i] == 'C')
            {
                first = i;
                break;
            }
        }
        if (first < 0)
        {
            return false;
        }
        char[] key = new char[len];
        for (int i = 0; i < len; i++)
        {
            char ch = CharUtils.ToLower(s[i]);
            key[i] = ch == 'ë' ? 'e' : ch;
        }
        if (KEEP_C_WORDS.Contains(key, 0, len))
        {
            return true;
        }
        for (int k = first + 1; k <= len; k++)
        {
            if (KEEP_C_PREFIXES.Contains(key, 0, k))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Normalize an input buffer of Albanian text.
    /// </summary>
    /// <param name="s">input buffer</param>
    /// <param name="len">length of input buffer</param>
    /// <returns>length of input buffer after normalization</returns>
    public virtual int Normalize(char[] s, int len)
    {
        bool keepC = KeepsC(s, len);
        for (int i = 0; i < len; i++)
        {
            switch (s[i])
            {
                case 'ë':
                case 'ê':
                case 'é':
                    s[i] = 'e';
                    break;
                case 'Ë':
                case 'Ê':
                case 'É':
                    s[i] = 'E';
                    break;
                case 'ç':
                    // ç is typed as c (no cedilla) and as q (the same sound to most speakers): one class,
                    // spelled q so the stemmer's palatal rules (miq / mik) still apply after folding
                    s[i] = 'q';
                    break;
                case 'c':
                    // unless the word really has a c (cili, kec): those are listed in cwords.txt
                    if (!keepC)
                    {
                        s[i] = 'q';
                    }
                    break;
                case 'Ç':
                    s[i] = 'Q';
                    break;
                case 'C':
                    if (!keepC)
                    {
                        s[i] = 'Q';
                    }
                    break;
                case 'â':
                case 'á':
                    s[i] = 'a';
                    break;
                case 'Â':
                case 'Á':
                    s[i] = 'A';
                    break;
                case 'î':
                case 'í':
                    s[i] = 'i';
                    break;
                case 'Î':
                case 'Í':
                    s[i] = 'I';
                    break;
                case 'ô':
                case 'ó':
                    s[i] = 'o';
                    break;
                case 'Ô':
                case 'Ó':
                    s[i] = 'O';
                    break;
                case 'û':
                case 'ú':
                    s[i] = 'u';
                    break;
                case 'Û':
                case 'Ú':
                    s[i] = 'U';
                    break;
                case '\u0308': // combining diaeresis (e + ̈ = ë)
                case '\u0327': // combining cedilla (c + ̧ = ç)
                case '\u0302': // combining circumflex (Gheg â ê î ô û)
                case '\u0301': // combining acute (Gheg á é í ó ú)
                    len = StemmerUtil.Delete(s, i, len);
                    i--;
                    break;
                case '\'': // apostrophe
                case '\u2019': // right single quotation mark
                case '\u02BC': // modifier letter apostrophe
                    if (i == 1 && len > 2)
                    {
                        // a one-letter elided clitic: ç'është, s'ka, t'i, m'u, q'u
                        len = StemmerUtil.DeleteN(s, 0, len, 2);
                        i = -1;
                    }
                    else
                    {
                        len = StemmerUtil.Delete(s, i, len);
                        i--;
                    }
                    break;
                default:
                    break;
            }
        }
        return len;
    }
}
