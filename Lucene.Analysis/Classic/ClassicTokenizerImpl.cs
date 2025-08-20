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

namespace Lucene.Analysis.Classic;
internal class ClassicTokenizerImpl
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
    private static readonly int[] ZZ_CMAP_TOP = ZzUnpackcmap_top();
    private static readonly string ZZ_CMAP_TOP_PACKED_0 = "\u0001\0\u0001Ā\u0001Ȁ\u0001̀\u0001Ѐ\u0001Ԁ\u0001؀\u0001܀" + "\u0001ࠀ\u0001ऀ\u0001\u0a00\u0001\u0b00\u0001ఀ\u0001ഀ\u0001\u0e00\u0001ༀ" + "\u0001က\u0001ᄀ\u0001ሀ\u0001ጀ\u0001᐀\u0001Ā\u0001ᔀ\u0001ᘀ" + "\u0001ᜀ\u0005ࠀ\u0001᠀\u0001ᤀ\u0001ᨀ\u0001ᬀ\u000eࠀ\u0001ᰀ" + "\u0001ᴀ\u0001ࠀ\u0001Ḁ\u0019ἀ\u0001 Qἀ\u0001℀\u0004Ā" + "\u0001∀\aࠀ+Ā\u0001⌀!ࠀ\u0001ἀ\u0001␀\u0001─" + "\u0001Ā\u0001☀\u0001✀\u0001⠀ကࠀ";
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
    private static readonly int[] ZZ_CMAP_BLOCKS = ZzUnpackcmap_blocks();
    private static readonly string ZZ_CMAP_BLOCKS_PACKED_0 = "&\0\u0001\u0001\u0001\u0002\u0004\0\u0001\u0003\u0001\u0004\u0001\u0005\u0001\u0003" + "\n\u0006\u0006\0\u0001\a\u001a\b\u0004\0\u0001\t\u0001\0\u001a\b" + "/\0\u0001\b\n\0\u0001\b\u0004\0\u0001\b\u0005\0\u0017\b" + "\u0001\0\u001f\b\u0001\0Ĩ\b\u0002\0\u0012\b\u001c\0^\b" + "\u0002\0\t\b\u0002\0\a\b\u000e\0\u0002\b\u000e\0\u0005\b" + "\t\0\u0001\b\u008b\0\u0001\b\v\0\u0001\b\u0001\0\u0003\b" + "\u0001\0\u0001\b\u0001\0\u0014\b\u0001\0,\b\u0001\0\b\b" + "\u0002\0\u001a\b\f\0\u0082\b\n\09\b\u0002\0\u0002\b" + "\u0002\0\u0002\b\u0003\0&\b\u0002\0\u0002\b7\0&\b" + "\u0002\0\u0001\b\a\0'\bH\0\u001b\b\u0005\0\u0003\b" + ".\0\u001a\b\u0005\0\v\b\u0015\0\n\u0006\a\0c\b" + "\u0001\0\u0001\b\u000f\0\u0002\b\t\0\n\u0006\u0003\b\u0013\0" + "\u0001\b\u0001\0\u001b\bS\0&\bş\05\b\u0003\0" + "\u0001\b\u0012\0\u0001\b\a\0\n\b\u0004\0\n\u0006\u0015\0" + "\b\b\u0002\0\u0002\b\u0002\0\u0016\b\u0001\0\a\b\u0001\0" + "\u0001\b\u0003\0\u0004\b\"\0\u0002\b\u0001\0\u0003\b\u0004\0" + "\n\u0006\u0002\b\u0013\0\u0006\b\u0004\0\u0002\b\u0002\0\u0016\b" + "\u0001\0\a\b\u0001\0\u0002\b\u0001\0\u0002\b\u0001\0\u0002\b" + "\u001f\0\u0004\b\u0001\0\u0001\b\a\0\n\u0006\u0002\0\u0003\b" + "\u0010\0\a\b\u0001\0\u0001\b\u0001\0\u0003\b\u0001\0\u0016\b" + "\u0001\0\a\b\u0001\0\u0002\b\u0001\0\u0005\b\u0003\0\u0001\b" + "\u0012\0\u0001\b\u000f\0\u0001\b\u0005\0\n\u0006\u0015\0\b\b" + "\u0002\0\u0002\b\u0002\0\u0016\b\u0001\0\a\b\u0001\0\u0002\b" + "\u0002\0\u0004\b\u0003\0\u0001\b\u001e\0\u0002\b\u0001\0\u0003\b" + "\u0004\0\n\u0006\u0015\0\u0006\b\u0003\0\u0003\b\u0001\0\u0004\b" + "\u0003\0\u0002\b\u0001\0\u0001\b\u0001\0\u0002\b\u0003\0\u0002\b" + "\u0003\0\u0003\b\u0003\0\b\b\u0001\0\u0003\b-\0\t\u0006" + "\u0015\0\b\b\u0001\0\u0003\b\u0001\0\u0017\b\u0001\0\n\b" + "\u0001\0\u0005\b&\0\u0002\b\u0004\0\n\u0006\u0015\0\b\b" + "\u0001\0\u0003\b\u0001\0\u0017\b\u0001\0\n\b\u0001\0\u0005\b" + "$\0\u0001\b\u0001\0\u0002\b\u0004\0\n\u0006\u0015\0\b\b" + "\u0001\0\u0003\b\u0001\0\u0017\b\u0001\0\u0010\b&\0\u0002\b" + "\u0004\0\n\u0006\u0015\0\u0012\b\u0003\0\u0018\b\u0001\0\t\b" + "\u0001\0\u0001\b\u0002\0\a\b9\0\u0001\n0\b\u0001\n" + "\u0002\b\f\n\a\b\t\n\n\u0006'\0\u0002\b\u0001\0" + "\u0001\b\u0002\0\u0002\b\u0001\0\u0001\b\u0002\0\u0001\b\u0006\0" + "\u0004\b\u0001\0\a\b\u0001\0\u0003\b\u0001\0\u0001\b\u0001\0" + "\u0001\b\u0002\0\u0002\b\u0001\0\u0004\b\u0001\0\u0002\b\t\0" + "\u0001\b\u0002\0\u0005\b\u0001\0\u0001\b\t\0\n\u0006\u0002\0" + "\u0002\b\"\0\u0001\b\u001f\0\n\u0006\u0016\0\b\b\u0001\0" + "\"\b\u001d\0\u0004\bt\0\"\b\u0001\0\u0005\b\u0001\0" + "\u0002\b\u0015\0\n\u0006\u0006\0\u0006\bJ\0&\b\n\0" + "'\b\t\0Z\b\u0005\0D\b\u0005\0R\b\u0006\0" + "\a\b\u0001\0?\b\u0001\0\u0001\b\u0001\0\u0004\b\u0002\0" + "\a\b\u0001\0\u0001\b\u0001\0\u0004\b\u0002\0'\b\u0001\0" + "\u0001\b\u0001\0\u0004\b\u0002\0\u001f\b\u0001\0\u0001\b\u0001\0" + "\u0004\b\u0002\0\a\b\u0001\0\u0001\b\u0001\0\u0004\b\u0002\0" + "\a\b\u0001\0\a\b\u0001\0\u0017\b\u0001\0\u001f\b\u0001\0" + "\u0001\b\u0001\0\u0004\b\u0002\0\a\b\u0001\0'\b\u0001\0" + "\u0013\b\u000e\0\t\u0006.\0U\b\f\0Ŭ\b\u0002\0" + "\b\b\n\0\u001a\b\u0005\0K\b\u0095\04\b,\0" + "\n\u0006&\0\n\u0006\u0006\0X\b\b\0)\bW\0" + "\u009c\b\u0004\0Z\b\u0006\0\u0016\b\u0002\0\u0006\b\u0002\0" + "&\b\u0002\0\u0006\b\u0002\0\b\b\u0001\0\u0001\b\u0001\0" + "\u0001\b\u0001\0\u0001\b\u0001\0\u001f\b\u0002\05\b\u0001\0" + "\a\b\u0001\0\u0001\b\u0003\0\u0003\b\u0001\0\a\b\u0003\0" + "\u0004\b\u0002\0\u0006\b\u0004\0\r\b\u0005\0\u0003\b\u0001\0" + "\a\b\u0082\0\u0001\b\u0082\0\u0001\b\u0004\0\u0001\b\u0002\0" + "\n\b\u0001\0\u0001\b\u0003\0\u0005\b\u0006\0\u0001\b\u0001\0" + "\u0001\b\u0001\0\u0001\b\u0001\0\u0004\b\u0001\0\u0003\b\u0001\0" + "\a\bË\0\u0002\b*\0\u0005\b\n\0ð\v\u0001\0" + "^\b\u0011\0\u0018\b8\0\u0090\v\u0080\0ǀ\v@\0" + "Ā\v\u008d\bs\0¤\b\\\0Ā\v\a\b\f\0" + "\u0005\b\u0005\0\u0001\b\u0001\0\n\b\u0001\0\r\b\u0001\0" + "\u0005\b\u0001\0\u0001\b\u0001\0\u0002\b\u0001\0\u0002\b\u0001\0" + "l\b!\0k\b\u0012\0@\b\u0002\06\b(\0" + "\f\bt\0\u0003\b\u0001\0\u0001\b\u0001\0\u0087\b\u0013\0" + "\n\u0006\a\0\u001a\b\u0006\0\u001a\b\n\0;\v\u001f\b" + "\u0003\0\u0006\b\u0002\0\u0006\b\u0002\0\u0006\b\u0002\0\u0003\b" + "#\0";
    private static int[] ZzUnpackcmap_blocks()
    {
        int[] result = new int[10496];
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
    private static readonly int[] ZZ_ACTION = ZzUnpackAction();
    private static readonly string ZZ_ACTION_PACKED_0 = "\u0001\0\u0001\u0001\u0003\u0002\u0001\u0003\n\0\u0001\u0002\u0001\0\u0006\u0004" + "\u0003\u0005\u0001\0\u0001\u0006\u0001\a\u0002\u0004\u0002\0\u0003\u0005\u0001\u0006" + "\u0001\u0005\u0002\b\u0004\0\u0001\b\u0001\t\u0001\b\u0001\n\u0001\u0005";
    private static int[] ZzUnpackAction()
    {
        int[] result = new int[50];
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
    private static readonly int[] ZZ_ROWMAP = ZzUnpackRowMap();
    private static readonly string ZZ_ROWMAP_PACKED_0 = "\0\0\0\f\0\u0018\0$\00\0\f\0<\0H" + "\0T\0`\0l\0x\0\u0084\0\u0090\0\u009c\0¨" + "\0´\0À\0Ì\0Ø\0ä\0ð\0ü\0Ĉ" + "\0Ĕ\0Ġ\0Ĭ\0ĸ\0l\0ń\0Ő\0Ŝ" + "\0Ũ\0Ŵ\0ƀ\0ƌ\0Ƙ\0Ƥ\0ư\0T" + "\0À\0Ƽ\0ǈ\0ǔ\0Ǡ\0Ǭ\0Ǹ\0Ȅ" + "\0Ȑ\0Ȝ";
    private static int[] ZzUnpackRowMap()
    {
        int[] result = new int[50];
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
        int l = packed.Length() - 1;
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
    private static readonly int[] ZZ_TRANS = ZzUnpacktrans();
    private static readonly string ZZ_TRANS_PACKED_0 = "\u0006\u0002\u0001\u0003\u0001\u0002\u0001\u0004\u0001\u0002\u0001\u0005\u0001\u0006\u000f\0" + "\u0001\a\u0001\b\u0001\t\u0001\u0003\u0001\n\u0001\u0003\u0001\b\u0001\u0005" + "\u0002\0\u0001\v\u0001\f\u0001\r\u0001\u000e\u0001\u000f\u0001\u0003\u0001\u0010" + "\u0001\u0011\u0001\u000e\u0001\u0005\u0004\0\u0001\r\u0001\u000e\u0001\u0012\u0001\u0005" + "\u0001\n\u0001\u0005\u0001\u000e\u0001\u0005\a\0\u0001\u0013\u0001\0\u0001\u0014" + "\u0001\0\u0001\u0015\a\0\u0001\u0016\u0001\0\u0001\u0017\u0001\0\u0001\u0018" + "\a\0\u0001\u0019\u0001\0\u0001\u001a\u0001\0\u0001\u001b\a\0\u0001\u001c" + "\u0001\0\u0001\u001c\u0001\0\u0001\u001c\t\0\u0001\u001d\v\0\u0001\u001e" + "\t\0\u0001\u001f\u0001\0\u0001\r\t\0\u0001 \u0001\0\u0001!" + "\u0001\0\u0001\"\a\0\u0001#\u0001\0\u0001$\u0001\0\u0001%" + "\a\0\u0001\u001c\u0001\0\u0001&\u0001\0\u0001\u001c\u0002\0\u0001\v" + "\u0001\f\u0001\r\u0001\u000e\u0001\u0012\u0001\u0003\u0001\u0010\u0001\u0011\u0001\u000e" + "\u0001\u0005\a\0\u0001#\u0001\0\u0001'\u0001\0\u0001%\u0004\0" + "\u0003\a\u0001\u0013\u0001\0\u0001\u0013\u0001\a\u0001\u0015\u0004\0\u0003\r" + "\u0001\u0013\u0001\0\u0001\u0014\u0001\r\u0001\u0015\u0004\0\u0003\r\u0001\u0015" + "\u0001\0\u0001\u0015\u0001\r\u0001\u0015\u0004\0\u0001\a\u0002\b\u0001\u0016" + "\u0001\n\u0001\u0016\u0001\b\u0001\u0018\u0004\0\u0001\r\u0002\u000e\u0001\u0016" + "\u0001\n\u0001\u0017\u0001\u000e\u0001\u0018\u0004\0\u0001\r\u0002\u000e\u0001\u0018" + "\u0001\n\u0001\u0018\u0001\u000e\u0001\u0018\u0004\0\u0001\a\u0001\b\u0001(" + "\u0001\u0019\u0001\n\u0001\u0019\u0001\b\u0001\u001b\u0004\0\u0001\r\u0001\u000e" + "\u0001)\u0001\u0019\u0001\n\u0001\u001a\u0001\u000e\u0001\u001b\u0004\0\u0001\r" + "\u0001\u000e\u0001)\u0001\u001b\u0001\n\u0001\u001b\u0001\u000e\u0001\u001b\u0005\0" + "\u0002*\u0001\u001c\u0001\0\u0001\u001c\u0001\0\u0001\u001c\u0003\0\u0001\f" + "\u0005\0\u0001\u001e\u0006\0\u0003+\u0001\u001f\u0001\0\u0001\u001f\u0001+" + "\u0005\0\u0001+\u0002,\u0001 \u0001\n\u0001 \u0001,\u0001\"" + "\u0005\0\u0002-\u0001 \u0001\n\u0001!\u0001-\u0001\"\u0005\0" + "\u0002-\u0001\"\u0001\n\u0001\"\u0001-\u0001\"\u0004\0\u0001+" + "\u0001,\u0001.\u0001#\u0001\n\u0001#\u0001,\u0001%\u0005\0" + "\u0001-\u0001/\u0001#\u0001\n\u0001'\u0001-\u0001%\u0005\0" + "\u0001-\u00010\u0001%\u0001\n\u0001%\u0001-\u0001%\u0005\0" + "\u0002*\u0001\u001c\u0001\0\u0001&\u0001\0\u0001\u001c\u0005\0\u0001-" + "\u00010\u0001#\u0001\n\u0001'\u0001-\u0001%\a\0\u00011" + "\u0001\0\u00011\u0001\0\u00011\a\0\u0001\u0015\u0001\0\u0001\u0015" + "\u0001\0\u0001\u0015\a\0\u0001\u0018\u0001\0\u0001\u0018\u0001\0\u0001\u0018" + "\a\0\u0001\"\u0001\0\u0001\"\u0001\0\u0001\"\a\0\u0001\u001b" + "\u0001\0\u0001\u001b\u0001\0\u0001\u001b\a\0\u0001%\u0001\0\u00012" + "\u0001\0\u0001%\a\0\u0001%\u0001\0\u0001%\u0001\0\u0001%" + "\u0005\0\u0002*\u00011\u0001\0\u00011\u0001\0\u00011\u0005\0" + "\u0001-\u0001/\u0001%\u0001\n\u0001%\u0001-\u0001%\u0001\0";
    private static int[] ZzUnpacktrans()
    {
        int[] result = new int[552];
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
    private static readonly string ZZ_ATTRIBUTE_PACKED_0 = "\u0001\0\u0001\t\u0003\u0001\u0001\t\n\0\u0001\u0001\u0001\0\t\u0001" + "\u0001\0\u0004\u0001\u0002\0\a\u0001\u0004\0\u0005\u0001";
    private static int[] ZzUnpackAttribute()
    {
        int[] result = new int[50];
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
    private System.IO.TextReader zzReader;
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
    public static readonly int ALPHANUM = ClassicTokenizer.ALPHANUM;
    public static readonly int APOSTROPHE = ClassicTokenizer.APOSTROPHE;
    public static readonly int ACRONYM = ClassicTokenizer.ACRONYM;
    public static readonly int COMPANY = ClassicTokenizer.COMPANY;
    public static readonly int EMAIL = ClassicTokenizer.EMAIL;
    public static readonly int HOST = ClassicTokenizer.HOST;
    public static readonly int NUM = ClassicTokenizer.NUM;
    public static readonly int CJ = ClassicTokenizer.CJ;
    public static readonly int ACRONYM_DEP = ClassicTokenizer.ACRONYM_DEP;
    public static readonly string[] TOKEN_TYPES = ClassicTokenizer.TOKEN_TYPES;
    public int Yychar()
    {
        // jflex supports > 2GB docs but not lucene
        return (int)(yychar);
    }

    /// <summary>
    /// Fills CharTermAttribute with the current token text.
    /// </summary>
    public void GetText(CharTermAttribute t)
    {
        t.CopyBuffer(zzBuffer, zzStartRead, zzMarkedPos - zzStartRead);
    }

    public void SetBufferSize(int numChars)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Creates a new scanner
    /// </summary>
    /// <param name = "in">the java.io.Reader to read input from.</param>
    internal ClassicTokenizerImpl(System.IO.TextReader @in)
    {
        this.zzReader = @in;
    }

    /// <summary>
    /// Returns the maximum size of the scanner buffer, which limits the size of tokens.
    /// </summary>
    private int ZzMaxBufferLen()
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
            return true;
            //throw new IOException("Reader returned 0 characters. See JFlex examples/zero-reader for a workaround.");
        }

        if (numRead > 0)
        {
            zzEndRead += numRead;
            if (Char.IsHighSurrogate(zzBuffer[zzEndRead - 1]))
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
    public void Yyreset(System.IO.TextReader reader)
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
        catch (IndexOutOfRangeException e)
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
                        break; /* ignore */
                    }

                    case 11:
                        break;
                    case 2:
                    {
                        return ALPHANUM;
                    }

                    case 12:
                        break;
                    case 3:
                    {
                        return CJ;
                    }

                    case 13:
                        break;
                    case 4:
                    {
                        return NUM;
                    }

                    case 14:
                        break;
                    case 5:
                    {
                        return HOST;
                    }

                    case 15:
                        break;
                    case 6:
                    {
                        return COMPANY;
                    }

                    case 16:
                        break;
                    case 7:
                    {
                        return APOSTROPHE;
                    }

                    case 17:
                        break;
                    case 8:
                    {
                        return ACRONYM_DEP;
                    }

                    case 18:
                        break;
                    case 9:
                    {
                        return ACRONYM;
                    }

                    case 19:
                        break;
                    case 10:
                    {
                        return EMAIL;
                    }

                    case 20:
                        break;
                    default:
                        ZzScanError(ZZ_NO_MATCH);
                        break;
                }
            }
        }
    }
}