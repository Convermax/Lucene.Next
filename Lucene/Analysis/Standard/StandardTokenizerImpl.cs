using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Standard;

/// <summary>
/// <para>
/// This class implements Word Break rules from the Unicode Text Segmentation algorithm, as specified
/// in <see href="http://unicode.org/reports/tr29/">Unicode Standard Annex #29</see>.
/// </para>
/// <para>
/// Tokens produced are of the following types:
/// </para>
/// <list type="bullet">
/// <item><description>&lt;ALPHANUM&gt;: A sequence of alphabetic and numeric characters</description></item>
/// <item><description>&lt;NUM&gt;: A number</description></item>
/// <item><description>&lt;SOUTHEAST_ASIAN&gt;: A sequence of characters from South and Southeast Asian languages,
///       including Thai, Lao, Myanmar, and Khmer</description></item>
/// <item><description>&lt;IDEOGRAPHIC&gt;: A single CJKV ideographic character</description></item>
/// <item><description>&lt;HIRAGANA&gt;: A single hiragana character</description></item>
/// <item><description>&lt;KATAKANA&gt;: A sequence of katakana characters</description></item>
/// <item><description>&lt;HANGUL&gt;: A sequence of Hangul characters</description></item>
/// <item><description>&lt;EMOJI&gt;: A sequence of Emoji characters</description></item>
/// </list>
/// </summary>
public sealed class StandardTokenizerImpl
{
    /// <summary>
    /// This character denotes the end of file.
    /// </summary>
    public static readonly int YYEOF = -1;
    /// <summary>
    /// Initial size of the lookahead buffer.
    /// </summary>
    private const int INITIAL_ZZ_BUFFERSIZE = 255;
    /// <summary>
    /// Initial size of the lookahead buffer.
    /// </summary>
    private int ZZ_BUFFERSIZE = INITIAL_ZZ_BUFFERSIZE;
    /// <summary>
    /// Lexical states.
    /// </summary>
    public static readonly int YYINITIAL = 0;
    /// <summary>
    /// ZZ_LEXSTATE[l] is the state in the DFA for the lexical state l ZZ_LEXSTATE[l+1] is the state in
    /// the DFA for the lexical state l at the beginning of a line l is of the form l = 2*k, k a non
    /// negative integer
    /// </summary>
    private static readonly int[] ZZ_LEXSTATE = new[]
    {
        0,
        0
    };
    /// <summary>
    /// Top-level table for translating characters to character classes
    /// </summary>
    private static readonly string ZZ_CMAP_TOP_PACKED_0 = "\u0001\0\u0001Ā\u0001Ȁ\u0001̀\u0001Ѐ\u0001Ԁ\u0001؀\u0001܀" + "\u0001ࠀ\u0001ऀ\u0001\u0a00\u0001\u0b00\u0001ఀ\u0001ഀ\u0001\u0e00\u0001ༀ" + "\u0001က\u0001ᄀ\u0001ሀ\u0001ጀ\u0001᐀\u0001Ā\u0001ᔀ\u0001ᘀ" + "\u0001ᜀ\u0001᠀\u0001ᤀ\u0001ᨀ\u0001ᬀ\u0001ᰀ\u0001Ā\u0001ᴀ" + "\u0001Ḁ\u0001ἀ\u0001 \u0001℀\u0001∀\u0001⌀\u0001␀\u0001─" + "\u0001 \u0001☀\u0001 \u0001✀\u0001⠀\u0001⤀\u0001⨀\u0001⬀" + "\u0001Ⰰ\u0001ⴀ\u0001⸀\u0001⼀\u0019　\u0001\u3100Q　\u0001㈀" + "\u0004Ā\u0001㌀\u0001Ā\u0001㐀\u0001㔀\u0001㘀\u0001㜀\u0001㠀" + "\u0001㤀+ᄀ\u0001㨀! \u0001　\u0001㬀\u0001㰀\u0001Ā" + "\u0001㴀\u0001㸀\u0001㼀\u0001䀀\u0001䄀\u0001䈀\u0001䌀\u0001䐀" + "\u0001䔀\u0001Ā\u0001䘀\u0001䜀\u0001䠀\u0001䤀\u0001䨀\u0001䬀" + "\u0001䰀\u0001 \u0001䴀\u0001一\u0001伀\u0001倀\u0001儀\u0001刀" + "\u0001匀\u0001吀\u0001唀\u0001嘀\u0001圀\u0001堀\u0001 \u0001夀" + "\u0001娀\u0001嬀\u0001 \u0003Ā\u0001尀\u0001崀\u0001帀\n " + "\u0004Ā\u0001开\u000f \u0002Ā\u0001怀! \u0002Ā\u0001愀" + "\u0001戀\u0002 \u0001挀\u0001搀@ \u0001攀\u0001昀\n " + "\u0001最\u0014 \u0001栀\u0001椀\u0001 \u0001樀\u0001欀\u0001氀" + "\u0001洀\u0002 \u0001渀\u0005 \u0001漀\u0001瀀\u0001焀\u0005 " + "\u0001爀\u0001猀\u0004 \u0001琀\u0001 \u0001甀\u0001瘀\u0001眀" + "\u0001砀\u0001礀\u0001稀\u0001笀\u0001簀\u0001紀\u0001縀\u0001缀" + "\u0004耀\u0001脀¦　\u0001舀\u0010　\u0001茀\u0001萀\u0015　" + "\u0001蔀\u001c　\u0001蘀\f \u0002　\u0001蜀ଅ \u0001蠀" + "\u0001褀˾ ";
    /// <summary>
    /// Top-level table for translating characters to character classes
    /// </summary>
    private static readonly int[] ZZ_CMAP_TOP = ZzUnpackcmapTop();
    private static int[] ZzUnpackcmapTop()
    {
        int[] result = new int[4352];
        int offset = 0;
        offset = ZzUnpackcmapTop(ZZ_CMAP_TOP_PACKED_0, offset, result);
        return result;
    }

    private static int ZzUnpackcmapTop(string packed, int offset, int[] result)
    {
        int i = 0;
        /* index in packed string  */
        int j = offset;
        /* index in unpacked array */
        int l = packed.Length;
        while (i < l)
        {
            int count = packed.CharAt(i++);
            int value = packed.CharAt(i++);
            do result[j++] = value;
            while (--count > 0);
        }

        return j;
    }

    /// <summary>
    /// Second-level tables for translating characters to character classes
    /// </summary>
    private static readonly string ZZ_CMAP_BLOCKS_PACKED_0 = "\"\0\u0001\u0001\u0001\u0002\u0003\0\u0001\u0003\u0002\0\u0001\u0002\u0001\0" + "\u0001\u0004\u0001\0\u0001\u0005\u0001\0\n\u0006\u0001\a\u0001\u0004\u0005\0" + "\u001a\b\u0004\0\u0001\t\u0001\0\u001a\b.\0\u0001\n\u0001\b" + "\u0002\0\u0001\v\u0001\n\u0006\0\u0001\b\u0001\0\u0001\a\u0002\0" + "\u0001\b\u0005\0\u0017\b\u0001\0\u001f\b\u0001\0Ǡ\b\u0006\0" + "\a\b\a\0\u0014\bp\v\u0005\b\u0001\0\u0002\b\u0002\0" + "\u0004\b\u0001\u0004\u0001\b\u0006\0\u0001\b\u0001\a\u0003\b\u0001\0" + "\u0001\b\u0001\0\u0014\b\u0001\0S\b\u0001\0\u008b\b\u0001\0" + "\a\v¦\b\u0001\0&\b\u0002\0\u0001\b\u0001\0\u0002\b" + "\u0001\0\u0001\b\u0001\0)\b\u0001\u0004\a\0-\v\u0001\0" + "\u0001\v\u0001\0\u0002\v\u0001\0\u0002\v\u0001\0\u0001\v\b\0" + "\u001b\f\u0004\0\u0004\f\u0001\b\u0001\a\v\0\u0006\v\u0006\0" + "\u0002\u0004\u0002\0\v\v\u0001\0\u0001\v\u0003\0+\b\u0015\v" + "\n\r\u0001\0\u0001\r\u0001\u0004\u0001\0\u0002\b\u0001\vc\b" + "\u0001\0\u0001\b\b\v\u0001\0\u0006\v\u0002\b\u0002\v\u0001\0" + "\u0004\v\u0002\b\n\r\u0003\b\u0002\0\u0001\b\u000f\0\u0001\v" + "\u0001\b\u0001\v\u001e\b\u001b\v\u0002\0Y\b\v\v\u0001\b" + "\u000e\0\n\r!\b\t\v\u0002\b\u0002\0\u0001\u0004\u0001\0" + "\u0001\b\u0002\0\u0001\v\u0002\0\u0016\b\u0004\v\u0001\b\t\v" + "\u0001\b\u0003\v\u0001\b\u0005\v\u0012\0\u0019\b\u0003\v\u0004\0" + "\v\b5\0\u0015\b\u0001\0\b\b\u0015\01\v6\b" + "\u0003\v\u0001\b\u0012\v\u0001\b\a\v\n\b\u0002\v\u0002\0" + "\n\r\u0001\0\u0010\b\u0003\v\u0001\0\b\b\u0002\0\u0002\b" + "\u0002\0\u0016\b\u0001\0\a\b\u0001\0\u0001\b\u0003\0\u0004\b" + "\u0002\0\u0001\v\u0001\b\a\v\u0002\0\u0002\v\u0002\0\u0003\v" + "\u0001\b\b\0\u0001\v\u0004\0\u0002\b\u0001\0\u0003\b\u0002\v" + "\u0002\0\n\r\u0002\b\n\0\u0001\b\u0001\0\u0001\v\u0002\0" + "\u0003\v\u0001\0\u0006\b\u0004\0\u0002\b\u0002\0\u0016\b\u0001\0" + "\a\b\u0001\0\u0002\b\u0001\0\u0002\b\u0001\0\u0002\b\u0002\0" + "\u0001\v\u0001\0\u0005\v\u0004\0\u0002\v\u0002\0\u0003\v\u0003\0" + "\u0001\v\a\0\u0004\b\u0001\0\u0001\b\a\0\n\r\u0002\v" + "\u0003\b\u0001\v\v\0\u0003\v\u0001\0\t\b\u0001\0\u0003\b" + "\u0001\0\u0016\b\u0001\0\a\b\u0001\0\u0002\b\u0001\0\u0005\b" + "\u0002\0\u0001\v\u0001\b\b\v\u0001\0\u0003\v\u0001\0\u0003\v" + "\u0002\0\u0001\b\u000f\0\u0002\b\u0002\v\u0002\0\n\r\t\0" + "\u0001\b\u0006\v\u0001\0\u0003\v\u0001\0\b\b\u0002\0\u0002\b" + "\u0002\0\u0016\b\u0001\0\a\b\u0001\0\u0002\b\u0001\0\u0005\b" + "\u0002\0\u0001\v\u0001\b\a\v\u0002\0\u0002\v\u0002\0\u0003\v" + "\b\0\u0002\v\u0004\0\u0002\b\u0001\0\u0003\b\u0002\v\u0002\0" + "\n\r\u0001\0\u0001\b\u0010\0\u0001\v\u0001\b\u0001\0\u0006\b" + "\u0003\0\u0003\b\u0001\0\u0004\b\u0003\0\u0002\b\u0001\0\u0001\b" + "\u0001\0\u0002\b\u0003\0\u0002\b\u0003\0\u0003\b\u0003\0\f\b" + "\u0004\0\u0005\v\u0003\0\u0003\v\u0001\0\u0004\v\u0002\0\u0001\b" + "\u0006\0\u0001\v\u000e\0\n\r\u0010\0\u0005\v\b\b\u0001\0" + "\u0003\b\u0001\0\u0017\b\u0001\0\u0010\b\u0003\0\u0001\b\a\v" + "\u0001\0\u0003\v\u0001\0\u0004\v\a\0\u0002\v\u0001\0\u0003\b" + "\u0005\0\u0002\b\u0002\v\u0002\0\n\r\u0010\0\u0001\b\u0003\v" + "\u0001\0\b\b\u0001\0\u0003\b\u0001\0\u0017\b\u0001\0\n\b" + "\u0001\0\u0005\b\u0002\0\u0001\v\u0001\b\a\v\u0001\0\u0003\v" + "\u0001\0\u0004\v\a\0\u0002\v\a\0\u0001\b\u0001\0\u0002\b" + "\u0002\v\u0002\0\n\r\u0001\0\u0002\b\r\0\u0004\v\u0001\0" + "\b\b\u0001\0\u0003\b\u0001\0)\b\u0002\v\u0001\b\a\v" + "\u0001\0\u0003\v\u0001\0\u0004\v\u0001\b\u0005\0\u0003\b\u0001\v" + "\a\0\u0003\b\u0002\v\u0002\0\n\r\n\0\u0006\b\u0002\0" + "\u0002\v\u0001\0\u0012\b\u0003\0\u0018\b\u0001\0\t\b\u0001\0" + "\u0001\b\u0002\0\a\b\u0003\0\u0001\v\u0004\0\u0006\v\u0001\0" + "\u0001\v\u0001\0\b\v\u0006\0\n\r\u0002\0\u0002\v\r\0" + "0\u000e\u0001\u000f\u0002\u000e\a\u000f\u0005\0\a\u000e\b\u000f\u0001\0" + "\n\r'\0\u0002\u000e\u0001\0\u0001\u000e\u0001\0\u0005\u000e\u0001\0" + "\u0018\u000e\u0001\0\u0001\u000e\u0001\0\n\u000e\u0001\u000f\u0002\u000e\t\u000f" + "\u0001\u000e\u0002\0\u0005\u000e\u0001\0\u0001\u000e\u0001\0\u0006\u000f\u0002\0" + "\n\r\u0002\0\u0004\u000e \0\u0001\b\u0017\0\u0002\v\u0006\0" + "\n\r\v\0\u0001\v\u0001\0\u0001\v\u0001\0\u0001\v\u0004\0" + "\u0002\v\b\b\u0001\0$\b\u0004\0\u0014\v\u0001\0\u0002\v" + "\u0005\b\v\v\u0001\0$\v\t\0\u0001\v9\0+\u000e" + "\u0014\u000f\u0001\u000e\n\r\u0006\0\u0006\u000e\u0004\u000f\u0004\u000e\u0003\u000f" + "\u0001\u000e\u0003\u000f\u0002\u000e\a\u000f\u0003\u000e\u0004\u000f\r\u000e\f\u000f" + "\u0001\u000e\u0001\u000f\n\r\u0004\u000f\u0002\u000e&\b\u0001\0\u0001\b" + "\u0005\0\u0001\b\u0002\0+\b\u0001\0\u0004\bĀ\u0010I\b" + "\u0001\0\u0004\b\u0002\0\a\b\u0001\0\u0001\b\u0001\0\u0004\b" + "\u0002\0)\b\u0001\0\u0004\b\u0002\0!\b\u0001\0\u0004\b" + "\u0002\0\a\b\u0001\0\u0001\b\u0001\0\u0004\b\u0002\0\u000f\b" + "\u0001\09\b\u0001\0\u0004\b\u0002\0C\b\u0002\0\u0003\v" + " \0\u0010\b\u0010\0V\b\u0002\0\u0006\b\u0003\0Ŭ\b" + "\u0002\0\u0011\b\u0001\0\u001a\b\u0005\0K\b\u0003\0\v\b" + "\a\0\r\b\u0001\0\u0004\b\u0003\v\v\0\u0012\b\u0003\v" + "\v\0\u0012\b\u0002\v\f\0\r\b\u0001\0\u0003\b\u0001\0" + "\u0002\v\f\04\u000e \u000f\u0003\0\u0001\u000e\u0004\0\u0001\u000e" + "\u0001\u000f\u0002\0\n\r!\0\u0004\v\u0001\0\n\r\u0006\0" + "Y\b\a\0\u0005\b\u0002\v\"\b\u0001\v\u0001\b\u0005\0" + "F\b\n\0\u001f\b\u0001\0\f\v\u0004\0\f\v\n\0" + "\n\r\u001e\u000e\u0002\0\u0005\u000e\v\0,\u000e\u0004\0\u001a\u000e" + "\u0006\0\n\r\u0001\u000e\u0003\0\u0002\u000e \0\u0017\b\u0005\v" + "\u0004\05\u000e\n\u000f\u0001\0\u001d\u000f\u0002\0\u0001\v\n\r" + "\u0006\0\n\r\u0006\0\u000e\u000e\u0002\0\u000f\vA\0\u0005\v" + "/\b\u0011\v\a\b\u0004\0\n\r\u0011\0\t\v\f\0" + "\u0003\v\u001e\b\r\v\u0002\b\n\r,\b\u000e\v\f\0" + "$\b\u0014\v\b\0\n\r\u0003\0\u0003\b\n\r$\b" + "\u0002\0\t\b\a\0+\b\u0002\0\u0003\b\u0010\0\u0003\v" + "\u0001\0\u0015\v\u0004\b\u0001\v\u0006\b\u0001\v\u0002\b\u0003\v" + "\u0001\b\u0005\0À\b:\v\u0001\0\u0005\v\u0016\b\u0002\0" + "\u0006\b\u0002\0&\b\u0002\0\u0006\b\u0002\0\b\b\u0001\0" + "\u0001\b\u0001\0\u0001\b\u0001\0\u0001\b\u0001\0\u001f\b\u0002\0" + "5\b\u0001\0\a\b\u0001\0\u0001\b\u0003\0\u0003\b\u0001\0" + "\a\b\u0003\0\u0004\b\u0002\0\u0006\b\u0004\0\r\b\u0005\0" + "\u0003\b\u0001\0\a\b\u000f\0\u0001\v\u0001\u0011\u0002\v\b\0" + "\u0002\u0005\n\0\u0001\u0005\u0002\0\u0001\a\u0002\0\u0005\v\u0001\t" + "\f\0\u0001\n\u0002\0\u0002\t\u0003\0\u0001\u0004\u0004\0\u0001\n" + "\n\0\u0001\t\v\0\u0005\v\u0001\0\n\v\u0001\0\u0001\b" + "\r\0\u0001\b\u0010\0\r\b3\0\u0013\v\u0001\u0012\r\v" + "\u0011\0\u0001\b\u0004\0\u0001\b\u0002\0\n\b\u0001\0\u0001\b" + "\u0003\0\u0005\b\u0004\0\u0001\n\u0001\0\u0001\b\u0001\0\u0001\b" + "\u0001\0\u0001\b\u0001\0\u0004\b\u0001\0\n\b\u0001\u0013\u0002\0" + "\u0004\b\u0005\0\u0005\b\u0004\0\u0001\b\u0011\0)\b\v\0" + "\u0006\n\u000f\0\u0002\nů\0\u0002\n\f\0\u0001\n_\0" + "\u0001\nF\0\u0001\n\u0019\0\v\n\u0004\0\u0003\n»\0" + "\f\b\u0001\u0013'\bÀ\0\u0002\n\n\0\u0001\n\t\0" + "\u0001\n:\0\u0004\n\u0001\0\u0006\n\u0001\0\f\n\u0001\0" + "r\n\n\0v\n\u0002\0\v\n\u0001\0\u0001\n\u0001\0" + "\u0001\n\u0006\0\u0001\n\u0003\0\u0001\n\u0006\0\u0001\n\n\0" + "\u0002\n\u000f\0\u0001\n\u0002\0\u0001\n\u0004\0\u0001\n\u0001\0" + "\u0001\n\u0004\0\u0003\n\u0001\0\u0001\n\v\0\u0005\n-\0" + "\u0003\n\t\0\u0001\n\u000e\0\u0001\n\u000e\0\u0001\nt\0" + "\u0002\nÏ\0\u0003\n\u0013\0\u0002\n3\0\u0001\n\u0004\0" + "\u0001\nª\0/\b\u0001\0/\b\u0001\0\u0085\b\u0006\0" + "\u0004\b\u0003\v\u0002\b\f\0&\b\u0001\0\u0001\b\u0005\0" + "\u0001\b\u0002\08\b\a\0\u0001\b\u000f\0\u0001\v\u0017\b" + "\t\0\a\b\u0001\0\a\b\u0001\0\a\b\u0001\0\a\b" + "\u0001\0\a\b\u0001\0\a\b\u0001\0\a\b\u0001\0\a\b" + "\u0001\0 \v/\0\u0001\bP\0\u001a\u0014\u0001\0Y\u0014" + "\f\0Ö\u0014/\0\u0001\b\u0001\0\u0001\u0014\u0019\0\t\u0014" + "\u0006\v\u0001\n\u0005\u0015\u0002\0\u0003\u0014\u0002\b\u0001\n\u0003\0" + "V\u0016\u0002\0\u0002\v\u0002\u0015\u0003\u0016[\u0015\u0001\0\u0004\u0015" + "\u0005\0+\b\u0001\0^\u0010\u0011\0\u001b\b5\0\u0010\u0015" + "\u0097\0\u0001\n\u0001\0\u0001\n6\0/\u0015\u0001\0X\u0015" + "¨\0ƶ\u0014J\0ð\u0014\u0010\0\u008d\bC\0.\b" + "\u0002\0\r\b\u0003\0\u0010\b\n\r\u0002\b\u0014\0/\b" + "\u0004\v\u0001\0\n\v\u0001\0\u001f\b\u0002\vP\b\u0002\v" + "%\0©\b\u0002\0\u0005\b0\0\v\b\u0001\v\u0003\b" + "\u0001\v\u0004\b\u0001\v\u0017\b\u0005\v\u0018\04\b\f\0" + "\u0002\v2\b\u0012\v\n\0\n\r\u0006\0\u0012\v\u0006\b" + "\u0003\0\u0001\b\u0001\0\u0002\b\u0001\v\n\r\u001c\b\b\v" + "\u0002\0\u0017\b\r\v\f\0\u001d\u0010\u0003\0\u0004\v/\b" + "\u000e\v\u000e\0\u0001\b\n\r\u0006\0\u0005\u000e\u0001\u000f\n\u000e" + "\n\r\u0005\u000e\u0001\0)\b\u000e\v\t\0\u0003\b\u0001\v" + "\b\b\u0002\v\u0002\0\n\r\u0006\0\u001b\u000e\u0003\u000f2\u000e" + "\u0001\u000f\u0001\u000e\u0003\u000f\u0002\u000e\u0002\u000f\u0005\u000e\u0002\u000f\u0001\u000e" + "\u0001\u000f\u0001\u000e\u0018\0\u0005\u000e\v\b\u0005\v\u0002\0\u0003\b" + "\u0002\v\n\0\u0006\b\u0002\0\u0006\b\u0002\0\u0006\b\t\0" + "\a\b\u0001\0\a\b\u0001\08\b\b\0s\b\b\v" + "\u0001\0\u0002\v\u0002\0\n\r\u0006\0¤\u0010\f\0\u0017\u0010" + "\u0004\01\u0010\u0004\0n\u0014\u0002\0j\u0014&\0\a\b" + "\f\0\u0005\b\u0005\0\u0001\f\u0001\v\n\f\u0001\0\r\f" + "\u0001\0\u0005\f\u0001\0\u0001\f\u0001\0\u0002\f\u0001\0\u0002\f" + "\u0001\0\n\fb\b!\0k\b\u0012\0@\b\u0002\0" + "6\b(\0\f\b\u0004\0\u000e\v\u0001\u0017\u0001\u0018\u0001\u0004" + "\u0002\0\u0001\a\u0001\u0004\v\0\u0010\v\u0003\0\u0002\t\u0018\0" + "\u0003\t\u0001\u0004\u0001\0\u0001\u0005\u0001\0\u0001\u0004\u0001\a\u001a\0" + "\u0005\b\u0001\0\u0087\b\u0002\0\u0001\v\a\0\u0001\u0005\u0004\0" + "\u0001\u0004\u0001\0\u0001\u0005\u0001\0\n\r\u0001\a\u0001\u0004\u0005\0" + "\u001a\b\u0004\0\u0001\t\u0001\0\u001a\b\v\08\u0015\u0002\v" + "\u001f\u0010\u0003\0\u0006\u0010\u0002\0\u0006\u0010\u0002\0\u0006\u0010\u0002\0" + "\u0003\u0010\u001c\0\u0003\v\u0004\0\f\b\u0001\0\u001a\b\u0001\0" + "\u0013\b\u0001\0\u0002\b\u0001\0\u000f\b\u0002\0\u000e\b\"\0" + "{\bE\05\b\u0088\0\u0001\v\u0082\0\u001d\b\u0003\0" + "1\b\u000f\0\u0001\v\u001f\0 \b\r\0\u001e\b\u0005\0" + "&\b\u0005\v\u0005\0\u001e\b\u0002\0$\b\u0004\0\b\b" + "\u0001\0\u0005\b*\0\u009e\b\u0002\0\n\r\u0006\0$\b" + "\u0004\0$\b\u0004\0(\b\b\04\b\u009c\07\b" + "\t\0\u0016\b\n\0\b\b\u0098\0\u0006\b\u0002\0\u0001\b" + "\u0001\0,\b\u0001\0\u0002\b\u0003\0\u0001\b\u0002\0\u0017\b" + "\n\0\u0017\b\t\0\u001f\bA\0\u0013\b\u0001\0\u0002\b" + "\n\0\u0016\b\n\0\u001a\bF\08\b\u0006\0\u0002\b" + "@\0\u0001\b\u0003\v\u0001\0\u0002\v\u0005\0\u0004\v\u0004\b" + "\u0001\0\u0003\b\u0001\0\u001d\b\u0002\0\u0003\v\u0004\0\u0001\v" + " \0\u001d\b\u0003\0\u001d\b#\0\b\b\u0001\0\u001c\b" + "\u0002\v\u0019\06\b\n\0\u0016\b\n\0\u0013\b\r\0" + "\u0012\bn\0I\b7\03\b\r\03\b\r\0" + "$\b\u0004\v\b\0\n\rÆ\0\u001d\b\n\0\u0001\b" + "\b\0\u0016\b\v\v\u008f\0\u0017\b\t\0\u0003\v5\b" + "\u000f\v\u001f\0\n\r\u000f\0\u0004\v-\b\v\v\u0002\0" + "\u0001\v\u000f\0\u0001\v\u0002\0\u0019\b\a\0\n\r\u0006\0" + "\u0003\v$\b\u000e\v\u0001\0\n\r\u0004\0\u0001\b\u0002\v" + "\t\0#\b\u0001\v\u0002\0\u0001\b\t\0\u0003\v0\b" + "\u000e\v\u0004\b\u0004\0\u0004\v\u0003\0\n\r\u0001\b\u0001\0" + "\u0001\b#\0\u0012\b\u0001\0\u0019\b\f\v\u0006\0\u0001\v" + "A\0\a\b\u0001\0\u0001\b\u0001\0\u0004\b\u0001\0\u000f\b" + "\u0001\0\n\b\a\0/\b\f\v\u0005\0\n\r\u0006\0" + "\u0004\v\u0001\0\b\b\u0002\0\u0002\b\u0002\0\u0016\b\u0001\0" + "\a\b\u0001\0\u0002\b\u0001\0\u0005\b\u0001\0\u0002\v\u0001\b" + "\a\v\u0002\0\u0002\v\u0002\0\u0003\v\u0002\0\u0001\b\u0006\0" + "\u0001\v\u0005\0\u0005\b\u0002\v\u0002\0\a\v\u0003\0\u0005\v" + "\u008b\05\b\u0012\v\u0004\b\u0005\0\n\r\u0004\0\u0001\v" + "\u0001\b \00\b\u0014\v\u0002\b\u0001\0\u0001\b\b\0" + "\n\r¦\0/\b\a\v\u0002\0\t\v\u0017\0\u0004\b" + "\u0002\v\"\00\b\u0011\v\u0003\0\u0001\b\v\0\n\r" + "&\0+\b\r\v\u0001\b\a\0\n\r6\0\u001b\u000e" + "\u0002\0\u000f\u000f\u0004\0\n\r\u0002\u000e\u0003\0\u0001\u000eÀ\0" + ",\b\u000f\ve\0@\b\n\r\u0015\0\u0001\b \0" + "\b\b\u0002\0'\b\a\v\u0002\0\a\v\u0001\b\u0001\0" + "\u0001\b\u0001\v\u001b\0\u0001\b\n\v(\b\a\v\u0001\b" + "\u0004\v\b\0\u0001\v\b\0\u0001\b\v\v.\b\u0010\v" + "\u0003\0\u0001\b\"\09\b\a\0\t\b\u0001\0%\b" + "\b\v\u0001\0\b\v\u0001\b\u000f\0\n\r\u0018\0\u001e\b" + "\u0002\0\u0016\v\u0001\0\u000e\vI\0\a\b\u0001\0\u0002\b" + "\u0001\0&\b\u0006\v\u0003\0\u0001\v\u0001\0\u0002\v\u0001\0" + "\a\v\u0001\b\u0001\v\b\0\n\r\u0006\0\u0006\b\u0001\0" + "\u0002\b\u0001\0 \b\u0005\v\u0001\0\u0002\v\u0001\0\u0005\v" + "\u0001\b\a\0\n\rĶ\0\u0013\b\u0004\v\t\0\u009a\b" + "f\0o\b\u0011\0Ä\b¼\0/\b\u0001\0\t\v" + "Ç\0G\b¹\09\b\a\0\u001f\b\u0001\0\n\r" + "f\0\u001e\b\u0002\0\u0005\v\v\00\b\a\v\t\0" + "\u0004\b\f\0\n\r\t\0\u0015\b\u0005\0\u0013\b°\0" + "@\b\u0080\0K\b\u0004\0\u0001\v\u0001\b7\v\a\0" + "\u0004\v\r\b@\0\u0002\b\u0001\0\u0001\b\u001c\0\u0001\u0015" + "Ğ\u00161\0\u0003\u0016\u0011\0\u0004\u0015\u0098\0k\b\u0005\0" + "\r\b\u0003\0\t\b\a\0\n\b\u0003\0\u0002\v\u0001\0" + "\u0004\vÁ\0\u0005\v\u0003\0\u0016\v\u0002\0\a\v\u001e\0" + "\u0004\v\u0094\0\u0003\v»\0U\b\u0001\0G\b\u0001\0" + "\u0002\b\u0002\0\u0001\b\u0002\0\u0002\b\u0002\0\u0004\b\u0001\0" + "\f\b\u0001\0\u0001\b\u0001\0\a\b\u0001\0A\b\u0001\0" + "\u0004\b\u0002\0\b\b\u0001\0\a\b\u0001\0\u001c\b\u0001\0" + "\u0004\b\u0001\0\u0005\b\u0001\0\u0001\b\u0003\0\a\b\u0001\0" + "Ŕ\b\u0002\0\u0019\b\u0001\0\u0019\b\u0001\0\u001f\b\u0001\0" + "\u0019\b\u0001\0\u001f\b\u0001\0\u0019\b\u0001\0\u001f\b\u0001\0" + "\u0019\b\u0001\0\u001f\b\u0001\0\u0019\b\u0001\0\b\b\u0002\0" + "2\r7\v\u0004\02\v\b\0\u0001\v\u000e\0\u0001\v" + "\u0016\0\u0005\v\u0001\0\u000f\vP\0\a\v\u0001\0\u0011\v" + "\u0002\0\a\v\u0001\0\u0002\v\u0001\0\u0005\vÕ\0-\b" + "\u0003\0\a\v\a\b\u0002\0\n\r\u0004\0\u0001\bű\0" + ",\b\u0004\v\n\r\u0006\0Å\b\v\0\a\v)\0" + "D\b\a\v\u0001\b\u0004\0\n\r¦\0\u0004\b\u0001\0" + "\u001b\b\u0001\0\u0002\b\u0001\0\u0001\b\u0002\0\u0001\b\u0001\0" + "\n\b\u0001\0\u0004\b\u0001\0\u0001\b\u0001\0\u0001\b\u0006\0" + "\u0001\b\u0004\0\u0001\b\u0001\0\u0001\b\u0001\0\u0001\b\u0001\0" + "\u0003\b\u0001\0\u0002\b\u0001\0\u0001\b\u0002\0\u0001\b\u0001\0" + "\u0001\b\u0001\0\u0001\b\u0001\0\u0001\b\u0001\0\u0001\b\u0001\0" + "\u0002\b\u0001\0\u0001\b\u0002\0\u0004\b\u0001\0\a\b\u0001\0" + "\u0004\b\u0001\0\u0004\b\u0001\0\u0001\b\u0001\0\n\b\u0001\0" + "\u0011\b\u0005\0\u0003\b\u0001\0\u0005\b\u0001\0\u0011\bD\0" + "Ā\n\r\0\u0003\n\u001f\0\u0001\n\u001a\b\u0006\0\u001a\b" + "\u0002\0\u0004\n\u0002\u0013\f\b\u0002\u0013\n\b\u0004\0\u0001\n" + "\u0002\0\n\n\u0012\09\n\u001a\u0019\u0001\u0016\u000f\n\n\0" + "\u0001\n\u0014\0\u0001\n\u0002\0\t\n\u0001\0\u0004\n\t\0" + "Ʋ\n\u0005\u001aľ\n\b\0Ċ\n0\0\u0080\nt\0" + "\f\nU\0+\n\f\0\u0004\n8\0\b\n\n\0" + "\u0006\n(\0\b\n\u001e\0R\n\f\0/\n\u0001\0" + "\n\n\u0001\0η\n\u0002\0×\u0014)\05\u0014\v\0" + "Þ\u0014\u0002\0Ƃ\u0014\u000e\0ı\u0014\u001f\0\u001e\u0014ã\0" + "\u0001\v\u001e\0_\u001b\u0001\u001c\u0080\0ð\v\u0010\0";
    /// <summary>
    /// Second-level tables for translating characters to character classes
    /// </summary>
    private static readonly int[] ZZ_CMAP_BLOCKS = ZzUnpackcmapBlocks();
    private static int[] ZzUnpackcmapBlocks()
    {
        int[] result = new int[35328];
        int offset = 0;
        offset = ZzUnpackcmapBlocks(ZZ_CMAP_BLOCKS_PACKED_0, offset, result);
        return result;
    }

    private static int ZzUnpackcmapBlocks(string packed, int offset, int[] result)
    {
        int i = 0;
        /* index in packed string  */
        int j = offset;
        /* index in unpacked array */
        int l = packed.Length;
        while (i < l)
        {
            int count = packed.CharAt(i++);
            int value = packed.CharAt(i++);
            do result[j++] = value;
            while (--count > 0);
        }

        return j;
    }

    /// <summary>
    /// Translates DFA states to action switch labels.
    /// </summary>
    private static readonly string ZZ_ACTION_PACKED_0 = "\u0001\0\u0002\u0001\u0001\u0002\u0001\u0003\u0001\u0001\u0001\u0004\u0001\u0003\u0001\u0002" + "\u0001\u0005\u0001\u0006\u0001\u0001\u0001\u0004\u0001\a\u0001\b\u0001\t\u0001\u0001" + "\u0001\u0004\u0001\0\u0001\u0004\u0002\0\u0001\u0002\u0001\u0004\u0001\u0002\u0001\0" + "\u0002\u0003\u0001\0\u0001\u0003\u0002\u0004\u0001\0\u0001\u0003\u0001\0\u0002\u0004" + "\u0001\0\u0004\u0004\u0001\0\u0001\u0004\u0002\0\u0001\u0004\u0002\u0003\u0002\u0004" + "\u0001\0\u0003\u0004\u0001\u0003\u0003\u0004";
    /// <summary>
    /// Translates DFA states to action switch labels.
    /// </summary>
    private static readonly int[] ZZ_ACTION = ZzUnpackAction();
    private static int[] ZzUnpackAction()
    {
        int[] result = new int[59];
        int offset = 0;
        offset = ZzUnpackAction(ZZ_ACTION_PACKED_0, offset, result);
        return result;
    }

    private static int ZzUnpackAction(string packed, int offset, int[] result)
    {
        int i = 0;
        /* index in packed string  */
        int j = offset;
        /* index in unpacked array */
        int l = packed.Length;
        while (i < l)
        {
            int count = packed.CharAt(i++);
            int value = packed.CharAt(i++);
            do result[j++] = value;
            while (--count > 0);
        }

        return j;
    }

    /// <summary>
    /// Translates a state to a row index in the transition table
    /// </summary>
    private static readonly string ZZ_ROWMAP_PACKED_0 = "\0\0\0\u001d\0:\0W\0t\0\u0091\0®\0Ë" + "\0è\0ą\0Ģ\0Ŀ\0Ŝ\0Ź\0Ɩ\0Ƴ" + "\0ǐ\0ǭ\0:\0Ȋ\0ȧ\0Ʉ\0ɡ\0ɾ" + "\0ʛ\0ʸ\0˕\0˲\0\u0091\0̏\0̬\0͉" + "\0ͦ\0\u0383\0Ŀ\0Π\0ν\0ǐ\0Ϛ\0Ϸ" + "\0Д\0б\0ю\0ѫ\0҈\0ҥ\0ӂ\0ӟ" + "\0Ӽ\0ԙ\0Զ\0Փ\0\u001d\0հ\0֍\0֪" + "\0ׇ\0t\0פ";
    /// <summary>
    /// Translates a state to a row index in the transition table
    /// </summary>
    private static readonly int[] ZZ_ROWMAP = ZzUnpackRowMap();
    private static int[] ZzUnpackRowMap()
    {
        int[] result = new int[59];
        int offset = 0;
        offset = ZzUnpackRowMap(ZZ_ROWMAP_PACKED_0, offset, result);
        return result;
    }

    private static int ZzUnpackRowMap(string packed, int offset, int[] result)
    {
        int i = 0;
        /* index in packed string  */
        int j = offset;
        /* index in unpacked array */
        int l = packed.Length - 1;
        while (i < l)
        {
            int high = packed.CharAt(i++) << 16;
            result[j++] = high | packed.CharAt(i++);
        }

        return j;
    }

    /// <summary>
    /// The transition table of the DFA
    /// </summary>
    private static readonly string ZZ_TRANS_PACKED_0 = "\u0002\u0002\u0001\u0003\u0003\u0002\u0001\u0004\u0001\u0002\u0001\u0005\u0001\u0006\u0001\a" + "\u0001\u0002\u0001\b\u0001\t\u0002\n\u0001\v\u0001\f\u0001\u0002\u0001\r" + "\u0001\u000e\u0001\u000f\u0001\u0010\u0002\u0002\u0001\u0011\u0001\u0012\u0002\u0002(\0" + "\u0001\u0013\u0003\0\u0001\u0013\u0001\0\u0001\u0013\u0001\u0014\u0005\0\u0001\u0015" + "\u0001\0\u0003\u0013\u0003\0\u0003\u0016\u0001\t\u0001\0\u0001\u0005\u0001\u0017" + "\u0001\0\u0001\u0004\u0001\b\u0001\t\u0001\0\u0001\u0004\u0001\u0005\u0001\u0004" + "\u0001\u0018\u0001\u0005\u0003\0\u0001\t\u0001\u0019\u0001\0\u0003\u0004\u0003\0" + "\u0001\u001a\u0001\0\u0001\u001a\u0001\u001b\u0001\u001a\u0001\u0005\u0001\u001c\u0001\0" + "\u0001\u0005\u0001\b\u0001\u001b\u0001\0\u0005\u0005\u0003\0\u0002\u0005\u0001\0" + "\u0003\u0005\u0006\0\u0001\t\u0001\0\u0001\u0005\u0001\u001d\u0001\0\u0001\u001d" + "\u0001\b\u0001\t\u0001\0\u0001\u001d\u0001\u0005\u0002\u001d\u0001\u0005\u0001\0" + "\u0001\u001e\u0001\0\u0002\u001d\u0001\0\u0003\u001d\v\0\u0001\a\u0003\0" + "\u0001\a\u0001\0\u0001\u001f\u0001\a\u0005\0\u0001 \u0001\0\u0003\a" + "\u0001\0\u0001!\u0001\0\u0001\"\u0001\0\u0001\u001a\u0001\u001b\u0001\u001a" + "\u0001\u0005\u0001\u001c\u0001\0\u0002\b\u0001\u001b\u0001\0\u0001\b\u0001\u0005" + "\u0002\b\u0001\u0005\u0003\0\u0002\b\u0001\0\u0003\b\u0003\0\u0003\u0016" + "\u0001\t\u0001\0\u0001\u0005\u0001\u0017\u0001\0\u0001\t\u0001\b\u0001\t" + "\u0001\0\u0001\t\u0001\u0005\u0002\t\u0001\u0005\u0003\0\u0002\t\u0001\0" + "\u0003\t\v\0\u0001\n\u0002\0\u0002\n\u0001\0\u0002\n\u0004\0" + "\u0002\n\u0001\0\u0003\n\u0003\0\u0001\u001a\u0001\0\u0001\u001a\u0001\u001b" + "\u0001\u001a\u0001\u0005\u0001\u001c\u0001\0\u0001\v\u0001\b\u0001\u001b\u0001\0" + "\u0004\v\u0001\u0005\u0003\0\u0002\v\u0001\0\u0003\v\n\0\u0001\a" + "\u0006\0\u0001#\u0001\0\u0001\a\f\0\u0001\u001a\u0001\0\u0001\u001a" + "\u0001\u001b\u0001\u001a\u0001\u0005\u0001\u001c\u0001\0\u0001\r\u0001\b\u0001\u001b" + "\u0001\0\u0001\r\u0001\u0005\u0001$\u0001\r\u0001\u0005\u0003\0\u0001\u0005" + "\u0001%\u0001\0\u0003\r\v\0\u0001\u000e\u0003\0\u0001\u000e\u0001\0" + "\u0002\u000e\u0004\0\u0002\u000e\u0001\0\u0003\u000e\t\0\u0001\u001c\u0001\0" + "\u0001\u000f\u0003\0\u0001\u000f\u0001\0\u0002\u000f\u0002\0\u0001\u000f\u0001\0" + "\u0002\u000f\u0001\0\u0003\u000f\v\0\u0001\u0010\u0003\0\u0001\u0010\u0001\0" + "\u0002\u0010\u0004\0\u0002\u0010\u0001\0\u0003\u0010\v\0\u0001&\u0003\0" + "\u0001&\u0001\0\u0002&\u0004\0\u0002&\u0001'\u0003&\v\0" + "\u0001\u0012\u0003\0\u0001\u0012\u0001\0\u0001(\u0001\u0012\a\0\u0003\u0012" + "\v\0\u0001\u0014\u0003\0\u0001\u0014\u0001\0\u0002\u0014\u0005\0\u0001\u0015" + "\u0001\0\u0003\u0014\u0012\0\u0001)\u0010\0\u0001\t\u0004\0\u0001\u0016" + "\u0001\0\u0001\t\u0001\0\u0001\u0016\u0001\0\u0002\u0016\u0004\0\u0002\u0016" + "\u0001\0\u0003\u0016\u0006\0\u0001\t\u0001\0\u0001\u0005\u0001\u0017\u0001\0" + "\u0001\u0017\u0001\b\u0001\t\u0001\0\u0001\u0017\u0001\u0005\u0002\u0017\u0001\u0005" + "\u0001\0\u0001\u001e\u0001\0\u0002\u0017\u0001\0\u0003\u0017\u0003\0\u0003\u0016" + "\u0001\t\u0001\0\u0001\u0005\u0001\u0017\u0001\0\u0001\u0018\u0001\b\u0001\t" + "\u0001\0\u0001\u0018\u0001\u0005\u0002\u0018\u0001\u0005\u0003\0\u0001\t\u0001\u0019" + "\u0001\0\u0003\u0018\u0003\0\u0003\u0016\u0001\t\u0001\0\u0001\u0005\u0001\u0017" + "\u0001\0\u0001\t\u0001\b\u0001\t\u0001\0\u0001\t\u0001\u0005\u0001\t" + "\u0001*\u0001\u0005\u0003\0\u0002\t\u0001\0\u0003\t\b\0\u0001\u0005" + "\u0002\0\u0001\u001a\u0001\u0005\u0002\0\u0001\u001a\u0001\u0005\u0002\u001a\u0001\u0005" + "\u0003\0\u0002\u001a\u0001\0\u0003\u001a\u0003\0\u0003+\u0001\u001b\u0001\0" + "\u0001\u0005\u0001\u001c\u0001\0\u0001\u001b\u0001\b\u0001\u001b\u0001\0\u0001\u001b" + "\u0001\u0005\u0002\u001b\u0001\u0005\u0003\0\u0002\u001b\u0001\0\u0003\u001b\u0006\0" + "\u0001\u001b\u0001\0\u0001\u0005\u0001\u001c\u0001\0\u0001\u001c\u0001\b\u0001\u001b" + "\u0001\0\u0001\u001c\u0001\u0005\u0002\u001c\u0001\u0005\u0001\0\u0001\u001e\u0001\0" + "\u0002\u001c\u0001\0\u0003\u001c\t\0\u0001\u001c\u0001\0\u0001\u001e\u0003\0" + "\u0001\u001e\u0001\0\u0002\u001e\u0002\0\u0001\u001e\u0001\0\u0002\u001e\u0001\0" + "\u0003\u001e\n\0\u0001,\u0001\a\u0003\0\u0001\a\u0001\0\u0001\u001f" + "\u0001\a\u0001,\u0004\0\u0001 \u0001\0\u0003\a\u0011\0\u0001-" + "\t\0\u0001.\f\0\u0001!\u0001\"\u0002\0\u0001!\u0001\0" + "\u0002!\u0004\0\u0002!\u0001\0\u0003!\u0006\0\u0001\u001b\u0001\0" + "\u0001\u0005\u0001\u001c\u0001\0\u0001\"\u0001\b\u0001\u001b\u0001\0\u0001\"" + "\u0001\u0005\u0002\"\u0001\u0005\u0003\0\u0002\"\u0001\0\u0003\"\u0003\0" + "\u0001\u001a\u0001\0\u0001\u001a\u0001\u001b\u0001\u001a\u0001\u0005\u0001\u001c\u0001," + "\u0001\r\u0001\b\u0001\u001b\u0001\0\u0001\r\u0001\u0005\u0001$\u0001\r" + "\u0001/\u0003\0\u0001\u0005\u0001%\u0001\0\u0003\r\u0003\0\u0001\u001a" + "\u0001\0\u0001\u001a\u0001\u001b\u0001\u001a\u0001\u0005\u0001\u001c\u0001\0\u0001\u0005" + "\u0001\b\u0001\u001b\u0001\0\u0002\u0005\u00010\u0002\u0005\u0003\0\u0002\u0005" + "\u0001\0\u0001\u0005\u00011\u0001\u0005\v\0\u0001'\u0003\0\u0001'" + "\u0001\0\u0002'\u0004\0\u0002'\u0001\0\u0003'\n\0\u0001," + "\u0001\u0012\u0003\0\u0001\u0012\u0001\0\u0001(\u0001\u0012\u0001,\u0006\0" + "\u0003\u0012\v\0\u0001)\u0003\0\u0001)\u0001\0\u0002)\a\0" + "\u0003)\u0003\0\u0003\u0016\u0001\t\u0001\0\u0001\u0005\u0001\u0017\u0001\0" + "\u0001*\u0001\b\u0001\t\u0001\0\u0001*\u0001\u0005\u0002*\u0001\u0005" + "\u0003\0\u0002\t\u0001\0\u0003*\u0006\0\u0001\u001b\u0004\0\u0001+" + "\u0001\0\u0001\u001b\u0001\0\u0001+\u0001\0\u0002+\u0004\0\u0002+" + "\u0001\0\u0003+\v\0\u0001,\u0003\0\u0001,\u0001\0\u00012" + "\u0001,\u0005\0\u00013\u0001\0\u0003,\n\0\u0001,\u0006\0" + "\u00014\u0001\0\u0001,\u0006\0\u0001\u0012\u001d\0\u0001.\u00015" + "\u0003\0\u0001\u001a\u0001\0\u0001\u001a\u0001\u001b\u0001\u001a\u0001\u0005\u0001\u001c" + "\u0001\0\u0001/\u0001\b\u0001\u001b\u0001\0\u0001/\u0001\u0005\u00016" + "\u0001/\u0001\u0005\u0003\0\u0001\u0005\u00017\u0001\0\u0003/\u0003\0" + "\u0001\u001a\u0001\0\u0001\u001a\u0001\u001b\u0001\u001a\u0001\u0005\u0001\u001c\u0001," + "\u0001\u0005\u0001\b\u0001\u001b\u0001\0\u0002\u0005\u00018\u0001\u0005\u0001/" + "\u0003\0\u0002\u0005\u0001\0\u00019\u0002\u0005\u0003\0\u0001\u001a\u0001\0" + "\u0001\u001a\u0001\u001b\u0001\u001a\u0001\u0005\u0001\u001c\u0001\0\u0001\u0005\u0001\b" + "\u0001\u001b\u0001\0\u0005\u0005\u0003\0\u0002\u0005\u0001\0\u0001\u0005\u00011" + "\u0001:\n\0\u0002,\u0003\0\u0001,\u0001\0\u00012\u0002," + "\u0004\0\u00013\u0001\0\u0003,\u0011\0\u0001-\u0015\0\u0001," + "\u0006\0\u00014\u0001\0\u0001,\f\0\u0001\u001a\u0001\0\u0001\u001a" + "\u0001\u001b\u0001\u001a\u0001\u0005\u0001\u001c\u0001,\u0001/\u0001\b\u0001\u001b" + "\u0001\0\u0001/\u0001\u0005\u00016\u0002/\u0003\0\u0001\u0005\u00017" + "\u0001\0\u0003/\u0003\0\u0001\u001a\u0001\0\u0001\u001a\u0001\u001b\u0001\u001a" + "\u0001\u0005\u0001\u001c\u0001\0\u0001\u0005\u0001\b\u0001\u001b\u0001\0\u0002\u0005" + "\u00010\u0002\u0005\u0003\0\u0002\u0005\u0001\0\u0003\u0005\u0003\0\u0001\u001a" + "\u0001\0\u0001\u001a\u0001\u001b\u0001\u001a\u0001\u0005\u0001\u001c\u0001,\u0001\u0005" + "\u0001\b\u0001\u001b\u0001\0\u0002\u0005\u00018\u0001\u0005\u0001/\u0003\0" + "\u0002\u0005\u0001\0\u0003\u0005\u0003\0\u0001\u001a\u0001\0\u0001\u001a\u0001\u001b" + "\u0001\u001a\u0001\u0005\u0001\u001c\u0001\0\u00019\u0001\b\u0001\u001b\u0001\0" + "\u00019\u0001\u0005\u0001;\u00019\u0001\u0005\u0003\0\u0002\u0005\u0001\0" + "\u00039\u0003\0\u0001\u001a\u0001\0\u0001\u001a\u0001\u001b\u0001\u001a\u0001\u0005" + "\u0001\u001c\u0001,\u00019\u0001\b\u0001\u001b\u0001\0\u00019\u0001\u0005" + "\u0001;\u00019\u0001/\u0003\0\u0002\u0005\u0001\0\u00039";

    /// <summary>
    /// The transition table of the DFA
    /// </summary>
    private static readonly int[] ZZ_TRANS = ZzUnpackTrans();
    private static int[] ZzUnpackTrans()
    {
        int[] result = new int[1537];
        int offset = 0;
        offset = ZzUnpacktrans(ZZ_TRANS_PACKED_0, offset, result);
        return result;
    }

    private static int ZzUnpacktrans(string packed, int offset, int[] result)
    {
        int i = 0;
        /* index in packed string  */
        int j = offset;
        /* index in unpacked array */
        int l = packed.Length;
        while (i < l)
        {
            int count = packed.CharAt(i++);
            int value = packed.CharAt(i++);
            value--;
            do result[j++] = value;
            while (--count > 0);
        }

        return j;
    }

    /// <summary>
    /// Error code for "Unknown internal scanner error".
    /// </summary>
    private static readonly int ZZ_UNKNOWN_ERROR = 0;
    /// <summary>
    /// Error code for "could not match input".
    /// </summary>
    private static readonly int ZZ_NO_MATCH = 1;
    /// <summary>
    /// Error code for "pushback value was too large".
    /// </summary>
    private static readonly int ZZ_PUSHBACK_2BIG = 2;
    /// <summary>
    /// Error messages for <see cref="ZZ_UNKNOWN_ERROR"/>, <see cref="ZZ_NO_MATCH"/>, and <see cref="ZZ_PUSHBACK_2BIG"/> respectively.
    /// </summary>
    private static readonly string[] ZZ_ERROR_MSG = new string[] { "Unknown internal scanner error", "Error: could not match input", "Error: pushback value was too large" };
    /// <summary>
    /// ZZ_ATTRIBUTE[aState] contains the attributes of state <c>aState</c>
    /// </summary>
    private static readonly string ZZ_ATTRIBUTE_PACKED_0 = "\u0001\0\u0001\t\u0010\u0001\u0001\0\u0001\u0001\u0002\0\u0003\u0001\u0001\0" + "\u0002\u0001\u0001\0\u0003\u0001\u0001\0\u0001\u0001\u0001\0\u0002\u0001\u0001\0" + "\u0004\u0001\u0001\0\u0001\u0001\u0002\0\u0005\u0001\u0001\0\u0001\t\u0006\u0001";
    /// <summary>
    /// ZZ_ATTRIBUTE[aState] contains the attributes of state <c>aState</c>
    /// </summary>
    private static readonly int[] ZZ_ATTRIBUTE = ZzUnpackAttribute();
    private static int[] ZzUnpackAttribute()
    {
        int[] result = new int[59];
        int offset = 0;
        offset = ZzUnpackAttribute(ZZ_ATTRIBUTE_PACKED_0, offset, result);
        return result;
    }

    private static int ZzUnpackAttribute(string packed, int offset, int[] result)
    {
        int i = 0;
        /* index in packed string  */
        int j = offset;
        /* index in unpacked array */
        int l = packed.Length;
        while (i < l)
        {
            int count = packed.CharAt(i++);
            int value = packed.CharAt(i++);
            do result[j++] = value;
            while (--count > 0);
        }

        return j;
    }

    /// <summary>
    /// Input device.
    /// </summary>
    private TextReader zzReader;
    /// <summary>
    /// Current state of the DFA.
    /// </summary>
    private int zzState;
    /// <summary>
    /// Current lexical state.
    /// </summary>
    private int zzLexicalState = YYINITIAL;
    /// <summary>
    /// This buffer contains the current text to be matched and is the source of the <see cref="Yytext()"/>
    /// string.
    /// </summary>
    private char[] zzBuffer = new char[Math.Min(INITIAL_ZZ_BUFFERSIZE, ZzMaxBufferLen())];
    /// <summary>
    /// Text position at the last accepting state.
    /// </summary>
    private int zzMarkedPos;
    /// <summary>
    /// Current text position in the buffer.
    /// </summary>
    private int zzCurrentPos;
    /// <summary>
    /// Marks the beginning of the <see cref="Yytext()"/> string in the buffer.
    /// </summary>
    private int zzStartRead;
    /// <summary>
    /// Marks the last character in the buffer, that has been read from input.
    /// </summary>
    private int zzEndRead;
    /// <summary>
    /// Whether the scanner is at the end of file.
    /// </summary>
    /// <seealso cref="YyatEOF"/>
    private bool zzAtEOF;
    /// <summary>
    /// <para>
    /// The number of occupied positions in <c>ZzBuffer</c> beyond <c>ZzEndRead</c>.
    /// </para>
    /// <para>
    /// When the last char read from the input is a lead/high surrogate, <see cref="ZzRefill"/> will hold
    /// it back at <c>zzBuffer[zzEndRead]</c> until the next refill, and <c>zzFinalHighSurrogate</c>
    /// will be 1. Otherwise, it will be 0.
    /// </para>
    /// </summary>
    private int zzFinalHighSurrogate = 0;
    /// <summary>
    /// Number of newlines encountered up to the start of the matched text.
    /// </summary>
    private int yyline;
    /// <summary>
    /// Number of characters from the last newline up to the start of the matched text.
    /// </summary>
    private int yycolumn;
    /// <summary>
    /// Number of characters up to the start of the matched text.
    /// </summary>
    private long yychar;
    /// <summary>
    /// Whether the scanner is currently at the beginning of a line.
    /// </summary>
    private bool zzAtBOL = true;
    /// <summary>
    /// Whether the user-EOF-code has already been executed.
    /// </summary>
    private bool zzEOFDone;
    /* user code: */
    /// <summary>
    /// Alphanumeric sequences
    /// </summary>
    public static readonly int WORD_TYPE = StandardTokenizer.ALPHANUM;
    /// <summary>
    /// Numbers
    /// </summary>
    public static readonly int NUMERIC_TYPE = StandardTokenizer.NUM;
    /// <summary>
    /// <para>
    /// Chars in class \p{Line_Break = Complex_Context} are from South East Asian scripts (Thai, Lao,
    /// Myanmar, Khmer, etc.). Sequences of these are kept together as as a single token rather than
    /// broken up, because the logic required to break them at word boundaries is too complex for
    /// UAX#29.
    /// </para>
    /// <para>
    /// See Unicode Line Breaking Algorithm: http://www.unicode.org/reports/tr14/#SA
    /// </para>
    /// </summary>
    public static readonly int SOUTH_EAST_ASIAN_TYPE = StandardTokenizer.SOUTHEAST_ASIAN;
    /// <summary>
    /// Ideographic token type
    /// </summary>
    public static readonly int IDEOGRAPHIC_TYPE = StandardTokenizer.IDEOGRAPHIC;
    /// <summary>
    /// Hiragana token type
    /// </summary>
    public static readonly int HIRAGANA_TYPE = StandardTokenizer.HIRAGANA;
    /// <summary>
    /// Katakana token type
    /// </summary>
    public static readonly int KATAKANA_TYPE = StandardTokenizer.KATAKANA;
    /// <summary>
    /// Hangul token type
    /// </summary>
    public static readonly int HANGUL_TYPE = StandardTokenizer.HANGUL;
    /// <summary>
    /// Emoji token type
    /// </summary>
    public static readonly int EMOJI_TYPE = StandardTokenizer.EMOJI;
    /// <summary>
    /// Character count processed so far
    /// </summary>
    public int Yychar()
    {
        // jflex supports > 2GB docs but not lucene
        return (int)yychar;
    }

    /// <summary>
    /// Fills CharTermAttribute with the current token text.
    /// </summary>
    public void GetText(ICharTermAttribute t)
    {
        t.CopyBuffer(zzBuffer, zzStartRead, zzMarkedPos - zzStartRead);
    }

    /// <summary>
    /// Sets the scanner buffer size in chars
    /// </summary>
    public void SetBufferSize(int numChars)
    {
        ZZ_BUFFERSIZE = numChars;
        char[] newZzBuffer = new char[ZZ_BUFFERSIZE];
        Array.Copy(zzBuffer, 0, newZzBuffer, 0, Math.Min(zzBuffer.Length, ZZ_BUFFERSIZE));
        zzBuffer = newZzBuffer;
    }

    /// <summary>
    /// Creates a new scanner
    /// </summary>
    /// <param name = "in">the java.io.Reader to read input from.</param>
    public StandardTokenizerImpl(TextReader @in)
    {
        this.zzReader = @in;
    }

    /// <summary>
    /// Returns the maximum size of the scanner buffer, which limits the size of tokens.
    /// </summary>
    private static int ZzMaxBufferLen()
    {
        return int.MaxValue;
    }

    /// <summary>
    /// Whether the scanner buffer can grow to accommodate a larger token.
    /// </summary>
    private bool ZzCanGrow()
    {
        return true;
    }

    /// <summary>
    /// Translates raw input code points to DFA table row
    /// </summary>
    private static int ZzCMap(int input)
    {
        int offset = input & 255;
        return offset == input ? ZZ_CMAP_BLOCKS[offset] : ZZ_CMAP_BLOCKS[ZZ_CMAP_TOP[input >> 8] | offset];
    }

    /// <summary>
    /// Refills the input buffer. Unlike in the default skeleton, the buffer never grows: once it is
    /// full, the scanner is told there is no more input, which cuts the current token short.
    /// </summary>
    /// <returns><c>false</c> iff there was new input.</returns>
    /// <exception cref="IOException">if any I/O-Error occurs</exception>
    private bool ZzRefill()
    {
        /* a high surrogate held back by the previous refill is part of the input again */
        bool heldBack = zzFinalHighSurrogate > 0;
        zzEndRead += zzFinalHighSurrogate;
        zzFinalHighSurrogate = 0;

        /* first: make room (if you can) */
        if (zzStartRead > 0)
        {
            Array.Copy(zzBuffer, zzStartRead, zzBuffer, 0, zzEndRead - zzStartRead);
            /* translate stored positions */
            zzEndRead -= zzStartRead;
            zzCurrentPos -= zzStartRead;
            zzMarkedPos -= zzStartRead;
            zzStartRead = 0;
        }

        /* is the buffer full? It is never expanded here. */
        if (zzEndRead >= zzBuffer.Length)
        {
            if (heldBack && zzCurrentPos > zzStartRead)
            {
                /* Keep holding the high surrogate back, so that the token is cut in front of it and not
                in the middle of a surrogate pair. */
                --zzEndRead;
                zzFinalHighSurrogate = 1;
                return true;
            }
            /* If a high surrogate is all there is in the buffer, it is passed on as new input. */
            return !heldBack;
        }

        /* fill the buffer with new input */
        int requested = zzBuffer.Length - zzEndRead;

        int numRead = zzReader.Read(zzBuffer, zzEndRead, requested);
        // a .NET reader returns 0 at the end of the text, where Java returns -1: that is the last line of this method
        if (numRead > 0)
        {
            zzEndRead += numRead;
            if (Char.IsHighSurrogate(zzBuffer[zzEndRead - 1]))
            {
                /* might be half of a character. Hold it back until the next refill has read more */
                --zzEndRead;
                zzFinalHighSurrogate = 1;
                if (numRead == 1 && !heldBack)
                {
                    /* Get more input. The recursion can only be one level deep, because of !heldBack. */
                    return ZzRefill();
                }
            }

            /* potentially more input available */
            return false;
        }

        /* When we get here, numRead is 0 and the reader is at the end of the stream. If the previous
        refill held back a high surrogate, that high surrogate is now a single last new input. */
        return !heldBack;
    }

    /// <summary>
    /// Closes the input reader.
    /// </summary>
    /// <exception cref="IOException">if the reader could not be closed.</exception>
    public void Yyclose()
    {
        // indicate end of file
        zzAtEOF = true;
        // invalidate buffer
        zzEndRead = zzStartRead;
        if (zzReader != null)
        {
            zzReader.Dispose();
        }
    }

    /// <summary>
    /// <para>
    /// Resets the scanner to read from a new input stream.
    /// </para>
    /// <para>
    /// Does not close the old reader.
    /// </para>
    /// <para>
    /// All internal variables are reset, the old input stream <b>cannot</b> be reused (internal
    /// buffer is discarded and lost). Lexical state is set to <c>YYINITIAL</c>.
    /// </para>
    /// <para>
    /// Internal scan buffer is resized down to its initial length, if it has grown.
    /// </para>
    /// </summary>
    /// <param name="reader">The new input stream.</param>
    public void Yyreset(TextReader reader)
    {
        zzReader = reader;
        zzEOFDone = false;
        YyResetPosition();
        zzLexicalState = YYINITIAL;
        int initBufferSize = Math.Min(ZZ_BUFFERSIZE, ZzMaxBufferLen());
        if (zzBuffer.Length > initBufferSize)
        {
            zzBuffer = new char[initBufferSize];
        }
    }

    /// <summary>
    /// Resets the input position.
    /// </summary>
    private void YyResetPosition()
    {
        zzAtBOL = true;
        zzAtEOF = false;
        zzCurrentPos = 0;
        zzMarkedPos = 0;
        zzStartRead = 0;
        zzEndRead = 0;
        zzFinalHighSurrogate = 0;
        yyline = 0;
        yycolumn = 0;
        yychar = 0L;
    }

    /// <summary>
    /// Returns whether the scanner has reached the end of the reader it reads from.
    /// </summary>
    /// <returns>whether the scanner has reached EOF.</returns>
    public bool YyatEOF()
    {
        return zzAtEOF;
    }

    /// <summary>
    /// Returns the current lexical state.
    /// </summary>
    /// <returns>the current lexical state.</returns>
    public int Yystate()
    {
        return zzLexicalState;
    }

    /// <summary>
    /// Enters a new lexical state.
    /// </summary>
    /// <param name = "newState">the new lexical state</param>
    public void Yybegin(int newState)
    {
        zzLexicalState = newState;
    }

    /// <summary>
    /// Returns the text matched by the current regular expression.
    /// </summary>
    /// <returns>the matched text.</returns>
    public string Yytext()
    {
        return new string(zzBuffer, zzStartRead, zzMarkedPos - zzStartRead);
    }

    /// <summary>
    /// <para>
    /// Returns the character at the given position from the matched text.
    /// </para>
    /// <para>
    /// It is equivalent to <c>yytext().charAt(pos)</c>, but faster.
    /// </para>
    /// </summary>
    /// <param name="position">the position of the character to fetch. A value from 0 to <c>yylength()-1</c>.</param>
    /// <returns>the character at <c>position</c>.</returns>
    public char Yycharat(int position)
    {
        return zzBuffer[zzStartRead + position];
    }

    /// <summary>
    /// How many characters were matched.
    /// </summary>
    /// <returns>the length of the matched text region.</returns>
    public int Yylength()
    {
        return zzMarkedPos - zzStartRead;
    }

    /// <summary>
    /// <para>
    /// Reports an error that occurred while scanning.
    /// </para>
    /// <para>
    /// In a well-formed scanner (no or only correct usage of <c>yypushback(int)</c> and a
    /// match-all fallback rule) this method will only be called with things that "Can't Possibly
    /// Happen".
    /// </para>
    /// <para>
    /// If this method is called, something is seriously wrong (e.g. a JFlex bug producing a faulty
    /// scanner etc.).
    /// </para>
    /// <para>
    /// Usual syntax/scanner level error handling should be done in error fallback rules.
    /// </para>
    /// </summary>
    /// <param name="errorCode">the code of the error message to display.</param>
    private static void ZzScanError(int errorCode)
    {
        string message;
        try
        {
            message = ZZ_ERROR_MSG[errorCode];
        }
        catch (IndexOutOfRangeException)
        {
            message = ZZ_ERROR_MSG[ZZ_UNKNOWN_ERROR];
        }

        throw new Exception(message);
    }

    /// <summary>
    /// <para>
    /// Pushes the specified amount of characters back into the input stream.
    /// </para>
    /// <para>
    /// They will be read again by then next call of the scanning method.
    /// </para>
    /// </summary>
    /// <param name="number">the number of characters to be read again. This number must not be greater than
    ///     <see cref="Yylength()"/>.</param>
    public void Yypushback(int number)
    {
        if (number > Yylength())
            ZzScanError(ZZ_PUSHBACK_2BIG);
        zzMarkedPos -= number;
    }

    /// <summary>
    /// Resumes scanning until the next regular expression is matched, the end of input is encountered
    /// or an I/O-Error occurs.
    /// </summary>
    /// <returns>the next token.</returns>
    /// <exception cref="IOException">if any I/O-Error occurs.</exception>
    public int GetNextToken()
    {
        int zzInput;
        int zzAction;
        // cached fields:
        int zzCurrentPosL;
        int zzMarkedPosL;
        int zzEndReadL = zzEndRead;
        char[] zzBufferL = zzBuffer;
        int[] zzTransL = ZZ_TRANS;
        int[] zzRowMapL = ZZ_ROWMAP;
        int[] zzAttrL = ZZ_ATTRIBUTE;
        while (true)
        {
            zzMarkedPosL = zzMarkedPos;
            yychar += zzMarkedPosL - zzStartRead;
            zzAction = -1;
            zzCurrentPosL = zzCurrentPos = zzStartRead = zzMarkedPosL;
            zzState = ZZ_LEXSTATE[zzLexicalState];
            // set up zzAction for empty match case:
            int zzAttributes = zzAttrL[zzState];
            if ((zzAttributes & 1) == 1)
            {
                zzAction = zzState;
            }

            {
                while (true)
                {
                    if (zzCurrentPosL < zzEndReadL)
                    {
                        zzInput = Character.CodePointAt(zzBufferL, zzCurrentPosL, zzEndReadL);
                        zzCurrentPosL += Character.CharCount(zzInput);
                    }
                    else if (zzAtEOF)
                    {
                        zzInput = YYEOF;
                        goto zzForAction;
                    }
                    else
                    {
                        // store back cached positions
                        zzCurrentPos = zzCurrentPosL;
                        zzMarkedPos = zzMarkedPosL;
                        bool eof = ZzRefill();
                        // get translated positions and possibly new buffer
                        zzCurrentPosL = zzCurrentPos;
                        zzMarkedPosL = zzMarkedPos;
                        zzBufferL = zzBuffer;
                        zzEndReadL = zzEndRead;
                        if (eof)
                        {
                            zzInput = YYEOF;
                            goto zzForAction;
                        }
                        else
                        {
                            zzInput = Character.CodePointAt(zzBufferL, zzCurrentPosL, zzEndReadL);
                            zzCurrentPosL += Character.CharCount(zzInput);
                        }
                    }

                    int zzNext = zzTransL[zzRowMapL[zzState] + ZzCMap(zzInput)];
                    if (zzNext == -1)
                        goto zzForAction;
                    zzState = zzNext;
                    zzAttributes = zzAttrL[zzState];
                    if ((zzAttributes & 1) == 1)
                    {
                        zzAction = zzState;
                        zzMarkedPosL = zzCurrentPosL;
                        if ((zzAttributes & 8) == 8)
                            goto zzForAction;
                    }
                }
            }
        zzForAction:

            // store back cached position
            zzMarkedPos = zzMarkedPosL;
            if (zzInput == YYEOF && zzStartRead == zzCurrentPos)
            {
                zzAtEOF = true;
                {
                    return YYEOF;
                }
            }
            else
            {
                switch (zzAction < 0 ? zzAction : ZZ_ACTION[zzAction])
                {
                    case 1:
                        {
                            break; /* Not numeric, word, ideographic, hiragana, emoji or SE Asian -- ignore it. */
                        }

                    case 10:
                        break;
                    case 2:
                        {
                            return NUMERIC_TYPE;
                        }

                    case 11:
                        break;
                    case 3:
                        {
                            return WORD_TYPE;
                        }

                    case 12:
                        break;
                    case 4:
                        {
                            return EMOJI_TYPE;
                        }

                    case 13:
                        break;
                    case 5:
                        {
                            return SOUTH_EAST_ASIAN_TYPE;
                        }

                    case 14:
                        break;
                    case 6:
                        {
                            return HANGUL_TYPE;
                        }

                    case 15:
                        break;
                    case 7:
                        {
                            return IDEOGRAPHIC_TYPE;
                        }

                    case 16:
                        break;
                    case 8:
                        {
                            return KATAKANA_TYPE;
                        }

                    case 17:
                        break;
                    case 9:
                        {
                            return HIRAGANA_TYPE;
                        }

                    case 18:
                        break;
                    default:
                        ZzScanError(ZZ_NO_MATCH);
                        break;
                }
            }
        }
    }
}
