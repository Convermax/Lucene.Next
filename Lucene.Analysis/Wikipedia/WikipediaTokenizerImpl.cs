using Lucene.Analysis.Tokenattributes;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Analysis.Wikipedia;
internal class WikipediaTokenizerImpl
{
    /// <summary>
    /// This character denotes the end of file.
    /// </summary>
    public static readonly int YYEOF = -1;
    /// <summary>
    /// Initial size of the lookahead buffer.
    /// </summary>
    private static readonly int ZZ_BUFFERSIZE = 4096;
    /// <summary>
    /// Lexical states.
    /// </summary>
    public static readonly int YYINITIAL = 0;
    public static readonly int CATEGORY_STATE = 2;
    public static readonly int INTERNAL_LINK_STATE = 4;
    public static readonly int EXTERNAL_LINK_STATE = 6;
    public static readonly int TWO_SINGLE_QUOTES_STATE = 8;
    public static readonly int THREE_SINGLE_QUOTES_STATE = 10;
    public static readonly int FIVE_SINGLE_QUOTES_STATE = 12;
    public static readonly int DOUBLE_EQUALS_STATE = 14;
    public static readonly int DOUBLE_BRACE_STATE = 16;
    public static readonly int STRING = 18;
    /// <summary>
    /// ZZ_LEXSTATE[l] is the state in the DFA for the lexical state l ZZ_LEXSTATE[l+1] is the state in
    /// the DFA for the lexical state l at the beginning of a line l is of the form l = 2*k, k a non
    /// negative integer
    /// </summary>
    private static readonly int[] ZZ_LEXSTATE = new[]
    {
        0,
        0,
        1,
        1,
        2,
        2,
        3,
        3,
        4,
        4,
        5,
        5,
        6,
        6,
        7,
        7,
        8,
        8,
        9,
        9
    };
    /// <summary>
    /// Top-level table for translating characters to character classes
    /// </summary>
    private static readonly int[] ZZ_CMAP_TOP = ZzUnpackcmap_top();
    private static readonly string ZZ_CMAP_TOP_PACKED_0 = "\u0001\0\u0005Ā\u0001Ȁ\u0002Ā\u0002̀\u0001Ѐ\u0001̀\u0001Ԁ" + "\u0001؀\u0001Ā\u0001܀\u0001ࠀ\u000eĀ\u0010ऀ\u0001\u0a00\u0001\u0b00" + "\u0001ऀ\u0001ఀ\u0019ഀ\u0001\u0e00Rഀ\fऀ+ༀ\u0001က" + "!ऀ\u0002ഀ\u0004ऀ\u0001ᄀကऀ";
    private static int[] ZzUnpackcmap_top()
    {
        int[] result = new int[4352];
        int offset = 0;
        offset = ZzUnpackcmap_top(ZZ_CMAP_TOP_PACKED_0, offset, result);
        return result;
    }

    private static int ZzUnpackcmap_top(string packed, int offset, int[] result)
    {
        int i = 0;
        /* index in packed string  */
        int j = offset;
        /* index in unpacked array */
        int l = packed.Length();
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
    private static readonly int[] ZZ_CMAP_BLOCKS = ZzUnpackcmap_blocks();
    private static readonly string ZZ_CMAP_BLOCKS_PACKED_0 = "\t\0\u0001\u0001\u0001\u0002\u0001\0\u0001\u0001\u0001\u0003\u0012\0\u0001\u0001" + "\u0001\0\u0001\u0004\u0001\u0005\u0002\0\u0001\u0006\u0001\a\u0004\0\u0001\b" + "\u0001\t\u0001\n\u0001\v\n\f\u0001\r\u0001\0\u0001\u000e\u0001\u000f" + "\u0001\u0010\u0001\u0005\u0001\u0011\u0002\u0012\u0001\u0013\u0005\u0012\u0001\u0014\u0011\u0012" + "\u0001\u0015\u0001\0\u0001\u0016\u0001\0\u0001\u0017\u0001\0\u0001\u0018\u0001\u0019" + "\u0002\u0012\u0001\u001a\u0001\u001b\u0001\u001c\u0001\u001d\u0001\u0014\u0004\u0012\u0001\u001e" + "\u0001\u001f\u0001 \u0001\u0012\u0001!\u0001\"\u0001#\u0003\u0012\u0001$" + "\u0001%\u0001\u0012\u0001&\u0001'\u0001(B\0\u0017\u0012\u0001\0" + "\u001f\u0012\u0001\0Ũ\u0012\n)\u0086\u0012\n)l\u0012\n)" + "v\u0012\n)v\u0012\n)w\u0012\t)v\u0012\n)" + "à\u0012\n)v\u0012\n)f\u0012\n)ƶ\u0012ŀ\0" + "Ő*`\0\u0090*\u0080\0ǀ*@\0ư+µ\0" + ";*=\u0012#\0";
    private static int[] ZzUnpackcmap_blocks()
    {
        int[] result = new int[4608];
        int offset = 0;
        offset = ZzUnpackcmap_blocks(ZZ_CMAP_BLOCKS_PACKED_0, offset, result);
        return result;
    }

    private static int ZzUnpackcmap_blocks(string packed, int offset, int[] result)
    {
        int i = 0;
        /* index in packed string  */
        int j = offset;
        /* index in unpacked array */
        int l = packed.Length();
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
    private static readonly int[] ZZ_ACTION = ZzUnpackAction();
    private static readonly string ZZ_ACTION_PACKED_0 = "\n\0\u0002\u0001\u0001\u0002\u0002\u0001\u0001\u0002\u0001\u0003\u0001\u0001\u0001\u0002" + "\u0001\u0004\u0001\u0002\u0001\u0005\u0001\u0006\u0002\u0005\u0001\a\u0001\u0005\u0001\b" + "\u0001\u0005\u0001\t\u0001\b\u0001\n\u0001\t\u0001\v\u0001\f\u0001\r" + "\u0001\u000e\u0001\r\u0001\u000f\u0001\u0010\u0001\u0011\u0002\b\u0002\u0012\u0001\u0013" + "\u0002\u0012\u0001\u0014\u0001\u0015\u0001\u0016\a\0\u0001\u0017\u0006\0\u0001\u0018" + "\u0001\u0019\u0002\0\u0001\u001a\u0001\u001b\u0001\t\u0001\0\u0001\u001c\u0001\u001d" + "\u0001\u001e\u0001\0\u0001\u001f\u0001\0\u0001 \t!\u0004\0\u0001\"" + "\u0001#\u0002!\u0002\0\u0001!\u0001$\u0001!\u0001$\u0001\"" + "\u0003\0\u0002!\u0001$\u0001\t\u0001%\u0003\0\u0001&\u0001'" + "\n\0\u0002(\u0003\0\u0002(\u0001\t\u0004\0\u0001)\u0001\0" + "\u0001\u0019\u0001$\u0001!\u0003\0\u0001\t\u0002\0\u0001*\u0018\0" + "\u0001+\u0002\0\u0001,\u0001-\u0001.";
    private static int[] ZzUnpackAction()
    {
        int[] result = new int[181];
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
        int l = packed.Length();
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
    private static readonly int[] ZZ_ROWMAP = ZzUnpackRowMap();
    private static readonly string ZZ_ROWMAP_PACKED_0 = "\0\0\0,\0X\0\u0084\0°\0Ü\0Ĉ\0Ĵ" + "\0Š\0ƌ\0Ƹ\0Ǥ\0Ȑ\0ȼ\0ɨ\0ʔ" + "\0ˀ\0ˬ\0̘\0Ƹ\0̈́\0Ƹ\0Ͱ\0Μ" + "\0ψ\0ϴ\0Р\0Ƹ\0ь\0Ѹ\0Μ\0Ƹ" + "\0Ҥ\0Ӑ\0Ӽ\0Ԩ\0Ք\0ր\0֬\0ט" + "\0؄\0ذ\0ٜ\0Ƹ\0ڈ\0ڴ\0Μ\0۠" + "\0܌\0Ƹ\0Ƹ\0ܸ\0ݤ\0ސ\0\u07bc\0ߨ" + "\0ࠔ\0ࡀ\0Ƹ\0\u086c\0࢘\0ࣄ\0ࣰ\0ज" + "\0ै\0ॴ\0ঠ\0ৌ\0৸\0Ƹ\0Ƹ\0ਤ" + "\0\u0a50\0\u0a7c\0\u0a7c\0Ƹ\0ન\0\u0ad4\0\u0b00\0ବ" + "\0\u0b58\0\u0b84\0ர\0\u0bdc\0ఈ\0ఴ\0ౠ\0ಌ" + "\0ಸ\0\u0ce4\0ഐ\0഼\0൨\0\u086c\0ඔ\0ව" + "\0෬\0ธ\0ไ\0\u0e70\0ຜ\0່\0\u0ef4\0༠" + "\0ཌ\0ླྀ\0ྤ\0࿐\0\u0ffc\0ဨ\0ၔ\0Ƹ" + "\0ႀ\0Ⴌ\0ი\0ᄄ\0Ƹ\0ᄰ\0ᅜ\0ᆈ" + "\0ᆴ\0ᇠ\0ሌ\0ሸ\0ቤ\0ነ\0ኼ\0የ" + "\0ጔ\0ፀ\0፬\0᎘\0ज\0ৌ\0Ꮔ\0Ᏸ" + "\0ᐜ\0ᑈ\0ᑴ\0ᒠ\0ᓌ\0Ƹ\0ᓸ\0ᔤ" + "\0ᕐ\0ᕼ\0ᖨ\0ᗔ\0ᘀ\0ᘬ\0Ƹ\0ᙘ" + "\0ᚄ\0ᚰ\0ᛜ\0ᜈ\0᜴\0ᝠ\0ឌ\0ី" + "\0៤\0᠐\0ᠼ\0ᡨ\0ᢔ\0ᣀ\0ᣬ\0ᤘ" + "\0᥄\0ᥰ\0ᦜ\0ᧈ\0᧴\0ᨠ\0ᩌ\0᩸" + "\0᪤\0\u1ad0\0Ƹ\0Ƹ\0Ƹ";
    private static int[] ZzUnpackRowMap()
    {
        int[] result = new int[181];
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
        int l = packed.Length();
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
    private static readonly int[] ZZ_TRANS = ZzUnpackTrans();
    private static readonly string ZZ_TRANS_PACKED_0 = "\a\v\u0001\f\u0004\v\u0001\r\u0001\v\u0001\u000e\u0001\u000f\u0002\v" + "\u0003\u0010\u0001\u0011\u0002\v\u000e\u0010\u0001\u0012\u0002\v\u0001\u0013\u0001\u0014" + "\u0001\u0015\f\u0016\u0001\u0017\u0001\u0016\u0001\u0018\u0003\u0016\u0003\u0017\u0001\u0016" + "\u0001\u0019\u0001\u0016\u000e\u0017\u0003\u0016\u0001\u0017\u0001\u0016\u0001\u0017\f\u0016" + "\u0001\u001a\u0001\u0016\u0001\u0018\u0003\u0016\u0003\u001a\u0001\u0016\u0001\u001b\u0001\u0016" + "\u000e\u001a\u0003\u0016\u0001\u001a\u0001\u0016\u0001\u001a\u0001\u001c\u0002\u0016\u0001\u001d" + "\b\u001c\u0001\u001e\u0001\u001c\u0001\u001f\u0003\u001c\u0003\u001e\u0001\u001c\u0001 " + "\u0001\u001c\u0005\u001e\u0001!\b\u001e\u0003\u001c\u0001\u001e\u0001\u001c\u0001\u001e" + "\a\u001c\u0001\"\u0004\u001c\u0001#\u0001\u001c\u0001\u001f\u0003\u001c\u0003#" + "\u0001$\u0002\u001c\u000e#\u0003\u001c\u0001#\u0001\u001c\u0001#\f\u001c" + "\u0001%\u0001\u001c\u0001\u001f\u0003\u001c\u0003%\u0001$\u0002\u001c\u000e%" + "\u0003\u001c\u0001%\u0001\u001c\u0001%\f\u001c\u0001%\u0001\u001c\u0001\u001f" + "\u0003\u001c\u0003%\u0001&\u0002\u001c\u000e%\u0003\u001c\u0001%\u0001\u001c" + "\u0001%\f\u001c\u0001'\u0001\u001c\u0001\u001f\u0001(\u0002\u001c\u0003'" + "\u0003\u001c\u000e'\u0003\u001c\u0001'\u0001\u001c\u0001'\f\u001c\u0001)" + "\u0001\u001c\u0001*\u0003\u001c\u0003)\u0003\u001c\u000e)\u0002\u001c\u0001+" + "\u0001)\u0001\u001c\u0001)\a,\u0001-\u0004,\u0001.\u0001," + "\u0001/\u00010\u0002,\u0003.\u00011\u0002,\u000e.\u0001," + "\u00012\u0001,\u0001.\u0001,\u0001.3\0\u00013,\0" + "\u00014\u00015\u00016\u00014\u0001\r\u0004\0\u00017\u0003\r" + "\u0002\0\u00015\u000e\r\u0003\0\u0001\r\u0001\0\u0001\u0015\v\0" + "\u00018\u00019\u0005\0\u00039\u0003\0\t9\u0001:\u00049" + "\u0003\0\u00019\u0001\0\u00019\u000f\0\u0001;\"\0\u0001<" + "\u0001=\u0001>\u0001?\u0001@\u0001>\u0001\r\u0004\0\u0001A" + "\u0003\u0010\u0002\0\u0001?\u000e\u0010\u0003\0\u0001\u0013\u0001\0\u0001\u0015" + "\u0015\0\u0001B<\0\u0001C\v\0\u0001<\u0001=\u00014" + "\u00015\u0001D\u00014\u0001\r\u0004\0\u0001A\u0003\u0013\u0002\0" + "\u00015\u000e\u0013\u0003\0\u0001\u0013\u0001\0\u0001\u0015\b\0\u0001>" + "\u0001?\u0001E\u0001>\u0001\u0015\u0004\0\u00017\u0003\u0015\u0002\0" + "\u0001?\u000e\u0015\u0003\0\u0001\u0015\u0001\0\u0001\u0015\f\0\u0001\u0017" + "\u0005\0\u0003\u0017\u0003\0\u000e\u0017\u0003\0\u0001\u0017\u0001\0\u0001\u0017" + "\v\0\u00018\u00019\u0005\0\u00039\u0003\0\u000e9\u0003\0" + "\u00019\u0001\0\u00019\u0016\0\u0001F!\0\u0001\u001a\u0005\0" + "\u0003\u001a\u0003\0\u000e\u001a\u0003\0\u0001\u001a\u0001\0\u0001\u001a\u0016\0" + "\u0001G\u0017\0\u0001\u00165\0\u0001\u001e\u0005\0\u0003\u001e\u0003\0" + "\u000e\u001e\u0003\0\u0001\u001e\u0001\0\u0001\u001e\f\0\u0001\u001e\u0005\0" + "\u0003\u001e\u0003\0\v\u001e\u0001H\u0002\u001e\u0003\0\u0001\u001e\u0001\0" + "\u0001\u001e\a\0\u0001I0\0\u0001#\u0005\0\u0003#\u0003\0" + "\u000e#\u0003\0\u0001#\u0001\0\u0001#\u0015\0\u0001J\"\0" + "\u0001%\u0005\0\u0003%\u0003\0\u000e%\u0003\0\u0001%\u0001\0" + "\u0001%\u0015\0\u0001K\"\0\u0001'\u0005\0\u0003'\u0003\0" + "\u000e'\u0003\0\u0001'\u0001\0\u0001'\u000f\0\u0001L(\0" + "\u0001)\u0005\0\u0003)\u0003\0\u000e)\u0003\0\u0001)\u0001\0" + "\u0001)\v\0\u0001M\u00019\u0005\0\u00039\u0003\0\u000e9" + "\u0003\0\u00019\u0001\0\u00019(\0\u0001L\n\0\u0001N" + "0\0\u0001.\u0005\0\u0003.\u0003\0\u000e.\u0003\0\u0001." + "\u0001\0\u0001.\u000f\0\u0001O1\0\u0001P\"\0\u0001Q" + "\u0005\0\u0003R\u0003\0\u000eR\u0003\0\u0001Q\u0001\0\u0001S" + "\f\0\u0001T\u0005\0\u0003U\u0003\0\u000eU\u0003\0\u0001T" + "\u0001\0\u0001V\f\0\u0001W\u0005\0\u0003X\u0003\0\u000eX" + "\u0003\0\u0001W\u0001\0\u0001Y\f\0\u0001Z\u0005\0\u0003Z" + "\u0003\0\u000eZ\u0003\0\u0001Z\u0001\0\u0001Z\f\0\u00019" + "\u0005\0\u00039\u0003\0\u000e9\u0003\0\u00019\u0001\0\u00019" + "\u0001\0\u0003[\b\0\u0001\\\u0003\0\u0001\u001c\u0001\0\u0003\\" + "\u0003\0\u000e\\\u0003\0\u0001\\\u0001\0\u0001\\\u0001\0\u0003[" + "\b\0\u0001\\\u0003\0\u0001\u001c\u0001\0\u0003\\\u0003\0\u0002\\" + "\u0001]\v\\\u0003\0\u0001\\\u0001\0\u0001\\\u0012\0\u0003^" + "\u0003\0\u000e^\u0003\0\u0001^\u0014\0\u0003_\u0003\0\u000e_" + "\u0003\0\u0001_\u000e\0\u0001`\u0005\0\u0003>\u0003\0\u000e>" + "\u0003\0\u0001`\u000e\0\u0001a\u0005\0\u0003b\u0003\0\u000eb" + "\u0003\0\u0001a\u0001\0\u0001c\f\0\u0001d\u0005\0\u0003e" + "\u0003\0\u000ee\u0003\0\u0001f\u0001\0\u0001g\f\0\u0001Z" + "\u0005\0\u0003h\u0003\0\u000eh\u0003\0\u0001h\u0001\0\u0001Z" + "\r\0\u0001i\u0005\0\u0001j,\0\u0001k#\0\u0001W" + "\u0005\0\u0003l\u0003\0\u000el\u0003\0\u0001m\u0001\0\u0001Y" + "\f\0\u0001d\u0005\0\u0003n\u0003\0\u000en\u0003\0\u0001d" + "\u0001\0\u0001g\f\0\u0001\u001e\u0005\0\u0003\u001e\u0003\0\v\u001e" + "\u0001o\u0002\u001e\u0003\0\u0001\u001e\u0001\0\u0001\u001e\a\0\u0001p" + "1\0\u0001q\u0005\0\u0001r$\0\u00019\u0005\0\u00039" + "\u0003\0\t9\u0001s\u00049\u0003\0\u00019\u0001\0\u00019" + "\a\0\u0001t3\0\u0001u)\0\u0001v\u0005\0\u0001w" + " \0\u00044\u0001Q\u0005\0\u0003Q\u0002\0\u00014\u000eQ" + "\u0003\0\u0001Q\u0001\0\u0001S\b\0\u0004>\u0001Q\u0005\0" + "\u0003R\u0002\0\u0001>\u000eR\u0003\0\u0001Q\u0001\0\u0001S" + "\b\0\u0004>\u0001S\u0005\0\u0003S\u0002\0\u0001>\u000eS" + "\u0003\0\u0001S\u0001\0\u0001S\b\0\u00014\u00025\u00014" + "\u0001T\u0004\0\u00017\u0003T\u0002\0\u00015\u000eT\u0003\0" + "\u0001T\u0001\0\u0001V\b\0\u0001>\u0002?\u0001>\u0001T" + "\u0004\0\u00017\u0003U\u0002\0\u0001?\u000eU\u0003\0\u0001T" + "\u0001\0\u0001V\b\0\u0001>\u0002?\u0001>\u0001V\u0004\0" + "\u00017\u0003V\u0002\0\u0001?\u000eV\u0003\0\u0001V\u0001\0" + "\u0001V\b\0\u00014\u00015\u00016\u00014\u0001W\u0004\0" + "\u00017\u0003W\u0002\0\u00015\u000eW\u0003\0\u0001W\u0001\0" + "\u0001Y\b\0\u0001>\u0001?\u0001E\u0001>\u0001W\u0004\0" + "\u00017\u0003X\u0002\0\u0001?\u000eX\u0003\0\u0001W\u0001\0" + "\u0001Y\b\0\u0001>\u0001?\u0001E\u0001>\u0001Y\u0004\0" + "\u00017\u0003Y\u0002\0\u0001?\u000eY\u0003\0\u0001Y\u0001\0" + "\u0001Y\t\0\u0002x\u0001\0\u0001Z\u0005\0\u0003Z\u0003\0" + "\u000eZ\u0003\0\u0001Z\u0001\0\u0001Z\u0001\0\u0003[\b\0" + "\u0001y\u0005\0\u0003y\u0003\0\u000ey\u0003\0\u0001y\u0001\0" + "\u0001y\u0001\0\u0003[\b\0\u0001\\\u0002\0\u0001z\u0001\u001c" + "\u0001\0\u0003\\\u0003\0\u000e\\\u0003\0\u0001\\\u0001\0\u0001\\" + "\u0001\0\u0003[\b\0\u0001\\\u0002\0\u0001z\u0001\u001c\u0001\0" + "\u0003\\\u0003\0\u0003\\\u0001{\n\\\u0003\0\u0001\\\u0001\0" + "\u0001\\\a\0\u0001=\n\0\u0003_\u0003\0\u000e_\u0003\0" + "\u0001_\n\0\u0004|\u0001`\u0005\0\u0003`\u0002\0\u0001|" + "\u000e`\u0003\0\u0001`\n\0\u0001|\u0002}\u0001|\u0001a" + "\u0004\0\u00017\u0003a\u0002\0\u0001}\u000ea\u0003\0\u0001a" + "\u0001\0\u0001c\t\0\u0002~\u0001\0\u0001a\u0004\0\u00017" + "\u0003b\u0002\0\u0001~\u000eb\u0003\0\u0001a\u0001\0\u0001c" + "\t\0\u0002~\u0001\0\u0001c\u0004\0\u00017\u0003c\u0002\0" + "\u0001~\u000ec\u0003\0\u0001c\u0001\0\u0001c\b\0\u0001|" + "\u0001}\u0001\u007f\u0001|\u0001d\u0004\0\u00017\u0003d\u0002\0" + "\u0001}\u000ed\u0003\0\u0001d\u0001\0\u0001g\t\0\u0001~" + "\u0001\u0080\u0001\0\u0001d\u0004\0\u00017\u0003e\u0002\0\u0001~" + "\u000ee\u0003\0\u0001f\u0001\0\u0001g\b\0\u0001|\u0001}" + "\u0001\u0081\u0001|\u0001d\u0004\0\u00017\u0003f\u0002\0\u0001}" + "\u000ef\u0003\0\u0001f\u0001\0\u0001g\t\0\u0001~\u0001\u0082" + "\u0001\0\u0001g\u0004\0\u00017\u0003g\u0002\0\u0001~\u000eg" + "\u0003\0\u0001g\u0001\0\u0001g\t\0\u0002x\u0001\0\u0001Z" + "\u0005\0\u0003h\u0003\0\u000eh\u0003\0\u0001h\u0001\0\u0001Z" + "\u0013\0\u0001j0\0\u0001\u00831\0\u0001\u0084\u0015\0\u0001>" + "\u0001?\u0001\u0085\u0001>\u0001W\u0004\0\u00017\u0003l\u0002\0" + "\u0001?\u000el\u0003\0\u0001m\u0001\0\u0001Y\b\0\u00014" + "\u00015\u0001\u0086\u00014\u0001W\u0004\0\u00017\u0003m\u0002\0" + "\u00015\u000em\u0003\0\u0001m\u0001\0\u0001Y\t\0\u0001~" + "\u0001\u0082\u0001\0\u0001d\u0004\0\u00017\u0003n\u0002\0\u0001~" + "\u000en\u0003\0\u0001d\u0001\0\u0001g\f\0\u0001\u001e\u0005\0" + "\u0003\u001e\u0003\0\b\u001e\u0001\u0087\u0005\u001e\u0003\0\u0001\u001e\u0001\0" + "\u0001\u001e\u0013\0\u0001r0\0\u0001\u0088\u0014\0\u0003[\b\0" + "\u0001\\\u0003\0\u0001\u001c\u0001\0\u0003\\\u0003\0\u0002\\\u0001\u0089" + "\v\\\u0003\0\u0001\\\u0001\0\u0001\\\a\0\u0001\u008a7\0" + "\u0001w0\0\u0001\u008b\u001f\0\u0001\u008c\u0005\0\u0003\u008c\u0003\0" + "\u000e\u008c\u0003\0\u0001\u008c\u0001\0\u0001\u008c\f\0\u0001y\u0002\0" + "\u0001z\u0002\0\u0003y\u0003\0\u000ey\u0003\0\u0001y\u0001\0" + "\u0001y\u0004\0\u0001\u008d(\0\u0003[\b\0\u0001\\\u0002\0" + "\u0001z\u0001\u008e\u0001\0\u0003\\\u0003\0\u000e\\\u0003\0\u0001\\" + "\u0001\0\u0001\\\f\0\u0001S\u0005\0\u0003S\u0003\0\u000eS" + "\u0003\0\u0001S\u0001\0\u0001S\f\0\u0001V\u0005\0\u0003V" + "\u0003\0\u000eV\u0003\0\u0001V\u0001\0\u0001V\f\0\u0001c" + "\u0005\0\u0003c\u0003\0\u000ec\u0003\0\u0001c\u0001\0\u0001c" + "\f\0\u0001Y\u0005\0\u0003Y\u0003\0\u000eY\u0003\0\u0001Y" + "\u0001\0\u0001Y\f\0\u0001g\u0005\0\u0003\u008f\u0003\0\u000e\u008f" + "\u0003\0\u0001\u008f\u0001\0\u0001g\f\0\u0001Y\u0005\0\u0003\u0090" + "\u0003\0\u000e\u0090\u0003\0\u0001\u0090\u0001\0\u0001Y\f\0\u0001g" + "\u0005\0\u0003g\u0003\0\u000eg\u0003\0\u0001g\u0001\0\u0001g" + "#\0\u0001\u0091#\0\u0001\u0092\u001c\0\u0001\u001e\u0001\u0093\u0004\0" + "\u0003\u001e\u0003\0\n\u001e\u0001\u0094\u0003\u001e\u0003\0\u0001\u001e\u0001\0" + "\u0001\u001e#\0\u0001\u0095\t\0\u0003[\b\0\u0001\\\u0002\0" + "\u0001z\u0001\u001c\u0001\0\u0003\\\u0003\0\u0003\\\u0001\u0096\n\\" + "\u0003\0\u0001\\\u0001\0\u0001\\\a\0\u0001\u0097G\0\u0001\u0098" + "\u0011\0\u0002x\u0001\0\u0001\u008c\u0005\0\u0003\u008c\u0003\0\u000e\u008c" + "\u0003\0\u0001\u008c\u0001\0\u0001\u008c\f\0\u0001\u0099\u0005\0\u0003\u0099" + "\u0003\0\u000e\u0099\u0003\0\u0001\u0099\u0001\0\u0001\u0099\t\0\u0001~" + "\u0001\u0080\u0001\0\u0001g\u0004\0\u00017\u0003\u008f\u0002\0\u0001~" + "\u000e\u008f\u0003\0\u0001\u008f\u0001\0\u0001g\b\0\u0001>\u0001?" + "\u0001\u0085\u0001>\u0001Y\u0004\0\u00017\u0003\u0090\u0002\0\u0001?" + "\u000e\u0090\u0003\0\u0001\u0090\u0001\0\u0001Y\u001a\0\u0001\u009a0\0" + "\u0001\u009b\u0017\0\u0001\u009c,\0\u0001\u001e\u0001\u0093\u0004\0\u0003\u001e" + "\u0003\0\u000e\u001e\u0003\0\u0001\u001e\u0001\0\u0001\u001e\u001a\0\u0001\u009d" + "\u0012\0\u0003[\b\0\u0001\\\u0002\0\u0001z\u0001L\u0001\0" + "\u0003\\\u0003\0\u000e\\\u0003\0\u0001\\\u0001\0\u0001\\\u001a\0" + "\u0001\u009e\u0015\0\u0001\u009f\a\0\u0001\u0099\u0005\0\u0003\u0099\u0003\0" + "\u000e\u0099\u0003\0\u0001\u0099\u0001\0\u0001\u0099\u001c\0\u0001 (\0" + "\u0001¡\u001d\0\u0001¢<\0\u0001£+\0\u0001¤\u0010\0" + "\u0003[\b\0\u0001y\u0003\0\u0001\u001c\u0001\0\u0003y\u0003\0" + "\u000ey\u0003\0\u0001y\u0001\0\u0001y\u001f\0\u0001¥+\0" + "\u0001¦\u0018\0\u0001§\u0005\0\u0003§\u0003\0\u000e§\u0003\0" + "\u0001§\u0001\0\u0001§\u001f\0\u0001¨+\0\u0001©-\0" + "\u0001ª.\0\u0001«\u0011\0\u0001¬\u0001\0\u0001§\u0005\0" + "\u0003§\u0003\0\u000e§\u0003\0\u0001§\u0001\0\u0001§!\0" + "\u0001­+\0\u0001®/\0\u0001¯\u001d\0\u0001\v \0" + "\u0001°\u0005\0\u0003°\u0003\0\u000e°\u0003\0\u0001°\u0001\0" + "\u0001°%\0\u0001±+\0\u0001²\u0013\0\u0001³#\0" + "\u0002°\u0001\0\u0005°\u0002\0\u0001°\u0002\0\u0003°\u0002\0" + "\u000f°\u0003\0\u0001°\u0001\0\u0001°\r\0\u0001´+\0" + "\u0001µ\u001e\0";
    private static int[] ZzUnpackTrans()
    {
        int[] result = new int[6908];
        int offset = 0;
        offset = ZzUnpackTrans(ZZ_TRANS_PACKED_0, offset, result);
        return result;
    }

    private static int ZzUnpackTrans(string packed, int offset, int[] result)
    {
        int i = 0;
        /* index in packed string  */
        int j = offset;
        /* index in unpacked array */
        int l = packed.Length();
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
    /// Error messages for {@link #ZZ_UNKNOWN_ERROR}, {@link #ZZ_NO_MATCH}, and {@link
    /// #ZZ_PUSHBACK_2BIG} respectively.
    /// </summary>
    private static readonly string[] ZZ_ERROR_MSG = new[]
    {
        "Unknown internal scanner error",
        "Error: could not match input",
        "Error: pushback value was too large"
    };
    /// <summary>
    /// ZZ_ATTRIBUTE[aState] contains the attributes of state {@code aState}
    /// </summary>
    private static readonly int[] ZZ_ATTRIBUTE = ZzUnpackAttribute();
    private static readonly string ZZ_ATTRIBUTE_PACKED_0 = "\n\0\u0001\t\b\u0001\u0001\t\u0001\u0001\u0001\t\u0005\u0001\u0001\t" + "\u0003\u0001\u0001\t\v\u0001\u0001\t\u0005\u0001\u0002\t\a\0\u0001\t" + "\u0006\0\u0002\u0001\u0002\0\u0002\t\u0001\u0001\u0001\0\u0002\u0001\u0001\t" + "\u0001\0\u0001\u0001\u0001\0\n\u0001\u0004\0\u0004\u0001\u0002\0\u0005\u0001" + "\u0003\0\u0004\u0001\u0001\t\u0003\0\u0001\u0001\u0001\t\n\0\u0002\u0001" + "\u0003\0\u0003\u0001\u0004\0\u0001\u0001\u0001\0\u0001\t\u0002\u0001\u0003\0" + "\u0001\u0001\u0002\0\u0001\t\u0018\0\u0001\u0001\u0002\0\u0003\t";
    private static int[] ZzUnpackAttribute()
    {
        int[] result = new int[181];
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
        int l = packed.Length();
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
    private java.io.Reader zzReader;
    /// <summary>
    /// Current state of the DFA.
    /// </summary>
    private int zzState;
    /// <summary>
    /// Current lexical state.
    /// </summary>
    private int zzLexicalState = YYINITIAL;
    /// <summary>
    /// This buffer contains the current text to be matched and is the source of the {@link #yytext()}
    /// string.
    /// </summary>
    private char[] zzBuffer = new char[ZZ_BUFFERSIZE];
    /// <summary>
    /// Text position at the last accepting state.
    /// </summary>
    private int zzMarkedPos;
    /// <summary>
    /// Current text position in the buffer.
    /// </summary>
    private int zzCurrentPos;
    /// <summary>
    /// Marks the beginning of the {@link #yytext()} string in the buffer.
    /// </summary>
    private int zzStartRead;
    /// <summary>
    /// Marks the last character in the buffer, that has been read from input.
    /// </summary>
    private int zzEndRead;
    /// <summary>
    /// Whether the scanner is at the end of file.
    /// </summary>
    /// <remarks>@see#yyatEOF</remarks>
    private bool zzAtEOF;
    /// <summary>
    /// The number of occupied positions in {@link #zzBuffer} beyond {@link #zzEndRead}.
    /// 
    /// <p>When a lead/high surrogate has been read from the input stream into the final {@link
    /// #zzBuffer} position, this will have a value of 1; otherwise, it will have a value of 0.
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
    public static readonly int ALPHANUM = WikipediaTokenizer.ALPHANUM_ID;
    public static readonly int APOSTROPHE = WikipediaTokenizer.APOSTROPHE_ID;
    public static readonly int ACRONYM = WikipediaTokenizer.ACRONYM_ID;
    public static readonly int COMPANY = WikipediaTokenizer.COMPANY_ID;
    public static readonly int EMAIL = WikipediaTokenizer.EMAIL_ID;
    public static readonly int HOST = WikipediaTokenizer.HOST_ID;
    public static readonly int NUM = WikipediaTokenizer.NUM_ID;
    public static readonly int CJ = WikipediaTokenizer.CJ_ID;
    public static readonly int INTERNAL_LINK = WikipediaTokenizer.INTERNAL_LINK_ID;
    public static readonly int EXTERNAL_LINK = WikipediaTokenizer.EXTERNAL_LINK_ID;
    public static readonly int CITATION = WikipediaTokenizer.CITATION_ID;
    public static readonly int CATEGORY = WikipediaTokenizer.CATEGORY_ID;
    public static readonly int BOLD = WikipediaTokenizer.BOLD_ID;
    public static readonly int ITALICS = WikipediaTokenizer.ITALICS_ID;
    public static readonly int BOLD_ITALICS = WikipediaTokenizer.BOLD_ITALICS_ID;
    public static readonly int HEADING = WikipediaTokenizer.HEADING_ID;
    public static readonly int SUB_HEADING = WikipediaTokenizer.SUB_HEADING_ID;
    public static readonly int EXTERNAL_LINK_URL = WikipediaTokenizer.EXTERNAL_LINK_URL_ID;
    private int currentTokType;
    private int numBalanced = 0;
    private int positionInc = 1;
    private int numLinkToks = 0;
    // Anytime we start a new on a Wiki reserved token (category, link, etc.) this value will be 0,
    // otherwise it will be the number of tokens seen
    // this can be useful for detecting when a new reserved token is encountered
    // see https://issues.apache.org/jira/browse/LUCENE-1133
    private int numWikiTokensSeen = 0;
    public static readonly string[] TOKEN_TYPES = WikipediaTokenizer.TOKEN_TYPES;
    /// <summary>
    /// Returns the number of tokens seen inside a category or link, etc.
    /// </summary>
    /// <returns>the number of tokens seen inside the context of wiki syntax.</returns>
    public int GetNumWikiTokensSeen()
    {
        return numWikiTokensSeen;
    }

    public int Yychar()
    {
        // jflex supports > 2GB docs but not lucene
        return (int)(yychar);
    }

    public int GetPositionIncrement()
    {
        return positionInc;
    }

    /// <summary>
    /// Fills Lucene token with the current token text.
    /// </summary>
    internal void GetText(CharTermAttribute t)
    {
        t.CopyBuffer(zzBuffer, zzStartRead, zzMarkedPos - zzStartRead);
    }

    internal int SetText(StringBuilder buffer)
    {
        int length = zzMarkedPos - zzStartRead;
        buffer.Append(zzBuffer, zzStartRead, length);
        return length;
    }

    internal void Reset()
    {
        currentTokType = 0;
        numBalanced = 0;
        positionInc = 1;
        numLinkToks = 0;
        numWikiTokensSeen = 0;
    }

    /// <summary>
    /// Creates a new scanner
    /// </summary>
    /// <param name = "in">the java.io.Reader to read input from.</param>
    internal WikipediaTokenizerImpl(java.io.Reader @in)
    {
        this.zzReader = @in;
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
    /// Refills the input buffer.
    /// </summary>
    /// <returns>{@code false} iff there was new input.</returns>
    /// <exception cref = "java.io.IOException">if any I/O-Error occurs</exception>
    private bool ZzRefill()
    {
        /* first: make room (if you can) */
        if (zzStartRead > 0)
        {
            zzEndRead += zzFinalHighSurrogate;
            zzFinalHighSurrogate = 0;
            Array.Copy(zzBuffer, zzStartRead, zzBuffer, 0, zzEndRead - zzStartRead);
            /* translate stored positions */
            zzEndRead -= zzStartRead;
            zzCurrentPos -= zzStartRead;
            zzMarkedPos -= zzStartRead;
            zzStartRead = 0;
        }

        /* is the buffer big enough? */
        if (zzCurrentPos >= zzBuffer.Length - zzFinalHighSurrogate)
        {
            /* if not: blow it up */
            char[] newBuffer = new char[zzBuffer.Length * 2];
            Array.Copy(zzBuffer, 0, newBuffer, 0, zzBuffer.Length);
            zzBuffer = newBuffer;
            zzEndRead += zzFinalHighSurrogate;
            zzFinalHighSurrogate = 0;
        }

        /* fill the buffer with new input */
        int requested = zzBuffer.Length - zzEndRead;
        int numRead = zzReader.Read(zzBuffer, zzEndRead, requested);
        /* not supposed to occur according to specification of java.io.Reader */
        if (numRead == 0)
        {
            throw new java.io.IOException("Reader returned 0 characters. See JFlex examples/zero-reader for a workaround.");
        }

        if (numRead > 0)
        {
            zzEndRead += numRead;
            if (Character.IsHighSurrogate(zzBuffer[zzEndRead - 1]))
            {
                if (numRead == requested)
                {
                    // We requested too few chars to encode a full Unicode character
                    --zzEndRead;
                    zzFinalHighSurrogate = 1;
                }
                else
                {
                    // There is room in the buffer for at least one more char
                    // Expecting to read a paired low surrogate char
                    int c = zzReader.Read();
                    if (c == -1)
                    {
                        return true;
                    }
                    else
                    {
                        zzBuffer[zzEndRead++] = (char)(c);
                    }
                }
            }

            /* potentially more input available */
            return false;
        }

        /* numRead < 0 ==> end of stream */
        return true;
    }

    /// <summary>
    /// Closes the input reader.
    /// </summary>
    /// <exception cref = "java.io.IOException">if the reader could not be closed.</exception>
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
    /// Resets the scanner to read from a new input stream.
    /// 
    /// <p>Does not close the old reader.
    /// 
    /// <p>All internal variables are reset, the old input stream <b>cannot</b> be reused (internal
    /// buffer is discarded and lost). Lexical state is set to {@code ZZ_INITIAL}.
    /// 
    /// <p>Internal scan buffer is resized down to its initial length, if it has grown.
    /// </summary>
    /// <param name = "reader">The new input stream.</param>
    public void Yyreset(java.io.Reader reader)
    {
        zzReader = reader;
        zzEOFDone = false;
        YyResetPosition();
        zzLexicalState = YYINITIAL;
        if (zzBuffer.Length > ZZ_BUFFERSIZE)
        {
            zzBuffer = new char[ZZ_BUFFERSIZE];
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
        return new string (zzBuffer, zzStartRead, zzMarkedPos - zzStartRead);
    }

    /// <summary>
    /// Returns the character at the given position from the matched text.
    /// 
    /// <p>It is equivalent to {@code yytext().charAt(pos)}, but faster.
    /// </summary>
    /// <param name = "position">the position of the character to fetch. A value from 0 to {@code yylength()-1}.</param>
    /// <returns>the character at {@code position}.</returns>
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
    /// Reports an error that occurred while scanning.
    /// 
    /// <p>In a well-formed scanner (no or only correct usage of {@code yypushback(int)} and a
    /// match-all fallback rule) this method will only be called with things that "Can't Possibly
    /// Happen".
    /// 
    /// <p>If this method is called, something is seriously wrong (e.g. a JFlex bug producing a faulty
    /// scanner etc.).
    /// 
    /// <p>Usual syntax/scanner level error handling should be done in error fallback rules.
    /// </summary>
    /// <param name = "errorCode">the code of the error message to display.</param>
    private static void ZzScanError(int errorCode)
    {
        string message;
        try
        {
            message = ZZ_ERROR_MSG[errorCode];
        }
        catch (IndexOutOfBoundsException e)
        {
            message = ZZ_ERROR_MSG[ZZ_UNKNOWN_ERROR];
        }

        throw new Exception(message);
    }

    /// <summary>
    /// Pushes the specified amount of characters back into the input stream.
    /// 
    /// <p>They will be read again by then next call of the scanning method.
    /// </summary>
    /// <param name = "number">the number of characters to be read again. This number must not be greater than
    ///     {@link #yylength()}.</param>
    public virtual void Yypushback(int number)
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
    /// <exception cref = "java.io.IOException">if any I/O-Error occurs.</exception>
    public virtual int GetNextToken()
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

            zzForAction:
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
                        break;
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
                            break;
                        }
                        else
                        {
                            zzInput = Character.CodePointAt(zzBufferL, zzCurrentPosL, zzEndReadL);
                            zzCurrentPosL += Character.CharCount(zzInput);
                        }
                    }

                    int zzNext = zzTransL[zzRowMapL[zzState] + ZzCMap(zzInput)];
                    if (zzNext == -1)
                        break;
                    zzState = zzNext;
                    zzAttributes = zzAttrL[zzState];
                    if ((zzAttributes & 1) == 1)
                    {
                        zzAction = zzState;
                        zzMarkedPosL = zzCurrentPosL;
                        if ((zzAttributes & 8) == 8)
                            break;
                    }
                }
            }

            // store back cached position
            zzMarkedPos = zzMarkedPosL;
            if (zzInput == YYEOF && zzStartRead == zzCurrentPos)
            {
                zzAtEOF = true;
                return YYEOF;
            }
            else
            {
                switch (zzAction < 0 ? zzAction : ZZ_ACTION[zzAction])
                {
                    case 1:
                    {
                        numWikiTokensSeen = 0;
                        positionInc = 1;
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 47:
                        break;
                    case 2:
                    {
                        positionInc = 1;
                        return ALPHANUM;
                    }

                    case 48:
                        break;
                    case 3:
                    {
                        numWikiTokensSeen = 0;
                        positionInc = 1;
                        currentTokType = EXTERNAL_LINK_URL;
                        Yybegin(EXTERNAL_LINK_STATE);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 49:
                        break;
                    case 4:
                    {
                        positionInc = 1;
                        return CJ;
                    }

                    case 50:
                        break;
                    case 5:
                    {
                        positionInc = 1;
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 51:
                        break;
                    case 6:
                    {
                        Yybegin(CATEGORY_STATE);
                        numWikiTokensSeen++;
                        return currentTokType;
                    }

                    case 52:
                        break;
                    case 7:
                    {
                        Yybegin(INTERNAL_LINK_STATE);
                        numWikiTokensSeen++;
                        return currentTokType;
                    }

                    case 53:
                        break;
                    case 8:
                    {
                        /* Break so we don't hit fall-through warning: */
                        break; /* ignore */
                    }

                    case 54:
                        break;
                    case 9:
                    {
                        if (numLinkToks == 0)
                        {
                            positionInc = 0;
                        }
                        else
                        {
                            positionInc = 1;
                        }

                        numWikiTokensSeen++;
                        currentTokType = EXTERNAL_LINK;
                        Yybegin(EXTERNAL_LINK_STATE);
                        numLinkToks++;
                        return currentTokType;
                    }

                    case 55:
                        break;
                    case 10:
                    {
                        numLinkToks = 0;
                        positionInc = 0;
                        Yybegin(YYINITIAL);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 56:
                        break;
                    case 11:
                    {
                        currentTokType = BOLD;
                        Yybegin(THREE_SINGLE_QUOTES_STATE);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 57:
                        break;
                    case 12:
                    {
                        currentTokType = ITALICS;
                        numWikiTokensSeen++;
                        Yybegin(STRING);
                        return currentTokType; /*italics*/
                    }

                    case 58:
                        break;
                    case 13:
                    {
                        currentTokType = EXTERNAL_LINK;
                        numWikiTokensSeen = 0;
                        Yybegin(EXTERNAL_LINK_STATE);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 59:
                        break;
                    case 14:
                    {
                        Yybegin(STRING);
                        numWikiTokensSeen++;
                        return currentTokType;
                    }

                    case 60:
                        break;
                    case 15:
                    {
                        currentTokType = HEADING;
                        Yybegin(DOUBLE_EQUALS_STATE);
                        numWikiTokensSeen++;
                        return currentTokType;
                    }

                    case 61:
                        break;
                    case 16:
                    {
                        currentTokType = SUB_HEADING;
                        numWikiTokensSeen = 0;
                        Yybegin(STRING);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 62:
                        break;
                    case 17:
                    {
                        Yybegin(DOUBLE_BRACE_STATE);
                        numWikiTokensSeen = 0;
                        return currentTokType;
                    }

                    case 63:
                        break;
                    case 18:
                    {
                        /* Break so we don't hit fall-through warning: */
                        break; /* ignore STRING */
                    }

                    case 64:
                        break;
                    case 19:
                    {
                        Yybegin(STRING);
                        numWikiTokensSeen++;
                        return currentTokType; /* STRING ALPHANUM*/
                    }

                    case 65:
                        break;
                    case 20:
                    {
                        numBalanced = 0;
                        numWikiTokensSeen = 0;
                        currentTokType = EXTERNAL_LINK;
                        Yybegin(EXTERNAL_LINK_STATE);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 66:
                        break;
                    case 21:
                    {
                        Yybegin(STRING);
                        return currentTokType; /*pipe*/
                    }

                    case 67:
                        break;
                    case 22:
                    {
                        numWikiTokensSeen = 0;
                        positionInc = 1;
                        if (numBalanced == 0)
                        {
                            numBalanced++;
                            Yybegin(TWO_SINGLE_QUOTES_STATE);
                        }
                        else
                        {
                            numBalanced = 0;
                        }

                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 68:
                        break;
                    case 23:
                    {
                        numWikiTokensSeen = 0;
                        positionInc = 1;
                        Yybegin(DOUBLE_EQUALS_STATE);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 69:
                        break;
                    case 24:
                    {
                        numWikiTokensSeen = 0;
                        positionInc = 1;
                        currentTokType = INTERNAL_LINK;
                        Yybegin(INTERNAL_LINK_STATE);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 70:
                        break;
                    case 25:
                    {
                        numWikiTokensSeen = 0;
                        positionInc = 1;
                        currentTokType = CITATION;
                        Yybegin(DOUBLE_BRACE_STATE);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 71:
                        break;
                    case 26:
                    {
                        Yybegin(YYINITIAL);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 72:
                        break;
                    case 27:
                    {
                        numLinkToks = 0;
                        Yybegin(YYINITIAL);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 73:
                        break;
                    case 28:
                    {
                        currentTokType = INTERNAL_LINK;
                        numWikiTokensSeen = 0;
                        Yybegin(INTERNAL_LINK_STATE);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 74:
                        break;
                    case 29:
                    {
                        currentTokType = INTERNAL_LINK;
                        numWikiTokensSeen = 0;
                        Yybegin(INTERNAL_LINK_STATE);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 75:
                        break;
                    case 30:
                    {
                        Yybegin(YYINITIAL);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 76:
                        break;
                    case 31:
                    {
                        numBalanced = 0;
                        currentTokType = ALPHANUM;
                        Yybegin(YYINITIAL);
                        /* Break so we don't hit fall-through warning: */
                        break; /*end italics*/
                    }

                    case 77:
                        break;
                    case 32:
                    {
                        numBalanced = 0;
                        numWikiTokensSeen = 0;
                        currentTokType = INTERNAL_LINK;
                        Yybegin(INTERNAL_LINK_STATE);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 78:
                        break;
                    case 33:
                    {
                        positionInc = 1;
                        return NUM;
                    }

                    case 79:
                        break;
                    case 34:
                    {
                        positionInc = 1;
                        return COMPANY;
                    }

                    case 80:
                        break;
                    case 35:
                    {
                        positionInc = 1;
                        return APOSTROPHE;
                    }

                    case 81:
                        break;
                    case 36:
                    {
                        positionInc = 1;
                        return HOST;
                    }

                    case 82:
                        break;
                    case 37:
                    {
                        currentTokType = BOLD_ITALICS;
                        Yybegin(FIVE_SINGLE_QUOTES_STATE);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 83:
                        break;
                    case 38:
                    {
                        numBalanced = 0;
                        currentTokType = ALPHANUM;
                        Yybegin(YYINITIAL);
                        /* Break so we don't hit fall-through warning: */
                        break; /*end bold*/
                    }

                    case 84:
                        break;
                    case 39:
                    {
                        numBalanced = 0;
                        currentTokType = ALPHANUM;
                        Yybegin(YYINITIAL);
                        /* Break so we don't hit fall-through warning: */
                        break; /*end sub header*/
                    }

                    case 85:
                        break;
                    case 40:
                    {
                        positionInc = 1;
                        return ACRONYM;
                    }

                    case 86:
                        break;
                    case 41:
                    {
                        positionInc = 1;
                        return EMAIL;
                    }

                    case 87:
                        break;
                    case 42:
                    {
                        numBalanced = 0;
                        currentTokType = ALPHANUM;
                        Yybegin(YYINITIAL);
                        /* Break so we don't hit fall-through warning: */
                        break; /*end bold italics*/
                    }

                    case 88:
                        break;
                    case 43:
                    {
                        positionInc = 1;
                        numWikiTokensSeen++;
                        Yybegin(EXTERNAL_LINK_STATE);
                        return currentTokType;
                    }

                    case 89:
                        break;
                    case 44:
                    {
                        numWikiTokensSeen = 0;
                        positionInc = 1;
                        currentTokType = CATEGORY;
                        Yybegin(CATEGORY_STATE);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 90:
                        break;
                    case 45:
                    {
                        currentTokType = CATEGORY;
                        numWikiTokensSeen = 0;
                        Yybegin(CATEGORY_STATE);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 91:
                        break;
                    case 46:
                    {
                        numBalanced = 0;
                        numWikiTokensSeen = 0;
                        currentTokType = CATEGORY;
                        Yybegin(CATEGORY_STATE);
                        /* Break so we don't hit fall-through warning: */
                        break;
                    }

                    case 92:
                        break;
                    default:
                        ZzScanError(ZZ_NO_MATCH);
                        break;
                }
            }
        }
    }
}