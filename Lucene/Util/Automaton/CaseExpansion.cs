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
using System.Globalization;

namespace Lucene.Util.Automaton;
internal sealed class CaseExpansion
{
    private CaseExpansion()
    {
    }

    /// <summary>
    /// Calls {@code fn} consumer with {@code c} itself and its {@code scf} mappings.
    /// </summary>
    internal static void Expand(int c, Action<int> fn)
    {
        // add codepoint
        fn.Accept(c);
        // add uppercase from tables
        int upper = CharUtils.ToUpper(c);
        if (upper != c)
        {
            fn.Accept(upper);
        }

        // add lowercase from tables
        int lower = CharUtils.ToLower(c);
        if (lower != c)
        {
            fn.Accept(lower);
        }

        // add special casing variants
        switch (c)
        {
            case 0x004B:
                // KELVIN SIGN
                fn.Accept(0x212A);
                break;
            case 0x0053:
                // LATIN SMALL LETTER LONG S
                fn.Accept(0x017F);
                break;
            case 0x006B:
                // KELVIN SIGN
                fn.Accept(0x212A);
                break;
            case 0x0073:
                // LATIN SMALL LETTER LONG S
                fn.Accept(0x017F);
                break;
            case 0x00B5:
                // GREEK SMALL LETTER MU
                fn.Accept(0x03BC);
                break;
            case 0x00C5:
                // ANGSTROM SIGN
                fn.Accept(0x212B);
                break;
            case 0x00DF:
                // LATIN CAPITAL LETTER SHARP S
                fn.Accept(0x1E9E);
                fn.Accept(0x1DF95); // LATIN SMALL LIGATURE LONG S WITH DESCENDER S
                break;
            case 0x00E5:
                // ANGSTROM SIGN
                fn.Accept(0x212B);
                break;
            case 0x017F:
                // LATIN SMALL LETTER S
                fn.Accept(0x0073);
                break;
            case 0x01C4:
                // LATIN CAPITAL LETTER D WITH SMALL LETTER Z WITH CARON
                fn.Accept(0x01C5);
                break;
            case 0x01C6:
                // LATIN CAPITAL LETTER D WITH SMALL LETTER Z WITH CARON
                fn.Accept(0x01C5);
                break;
            case 0x01C7:
                // LATIN CAPITAL LETTER L WITH SMALL LETTER J
                fn.Accept(0x01C8);
                break;
            case 0x01C9:
                // LATIN CAPITAL LETTER L WITH SMALL LETTER J
                fn.Accept(0x01C8);
                break;
            case 0x01CA:
                // LATIN CAPITAL LETTER N WITH SMALL LETTER J
                fn.Accept(0x01CB);
                break;
            case 0x01CC:
                // LATIN CAPITAL LETTER N WITH SMALL LETTER J
                fn.Accept(0x01CB);
                break;
            case 0x01F1:
                // LATIN CAPITAL LETTER D WITH SMALL LETTER Z
                fn.Accept(0x01F2);
                break;
            case 0x01F3:
                // LATIN CAPITAL LETTER D WITH SMALL LETTER Z
                fn.Accept(0x01F2);
                break;
            case 0x0345:
                // GREEK SMALL LETTER IOTA
                fn.Accept(0x03B9);
                // GREEK PROSGEGRAMMENI
                fn.Accept(0x1FBE);
                break;
            case 0x0390:
                // GREEK SMALL LETTER IOTA WITH DIALYTIKA AND OXIA
                fn.Accept(0x1FD3);
                break;
            case 0x0392:
                // GREEK BETA SYMBOL
                fn.Accept(0x03D0);
                break;
            case 0x0395:
                // GREEK LUNATE EPSILON SYMBOL
                fn.Accept(0x03F5);
                break;
            case 0x0398:
                // GREEK THETA SYMBOL
                fn.Accept(0x03D1);
                // GREEK CAPITAL THETA SYMBOL
                fn.Accept(0x03F4);
                break;
            case 0x0399:
                // COMBINING GREEK YPOGEGRAMMENI
                fn.Accept(0x0345);
                // GREEK PROSGEGRAMMENI
                fn.Accept(0x1FBE);
                break;
            case 0x039A:
                // GREEK KAPPA SYMBOL
                fn.Accept(0x03F0);
                break;
            case 0x039C:
                // MICRO SIGN
                fn.Accept(0x00B5);
                break;
            case 0x03A0:
                // GREEK PI SYMBOL
                fn.Accept(0x03D6);
                break;
            case 0x03A1:
                // GREEK RHO SYMBOL
                fn.Accept(0x03F1);
                break;
            case 0x03A3:
                // GREEK SMALL LETTER FINAL SIGMA
                fn.Accept(0x03C2);
                break;
            case 0x03A6:
                // GREEK PHI SYMBOL
                fn.Accept(0x03D5);
                break;
            case 0x03A9:
                // OHM SIGN
                fn.Accept(0x2126);
                break;
            case 0x03B0:
                // GREEK SMALL LETTER UPSILON WITH DIALYTIKA AND OXIA
                fn.Accept(0x1FE3);
                break;
            case 0x03B2:
                // GREEK BETA SYMBOL
                fn.Accept(0x03D0);
                break;
            case 0x03B5:
                // GREEK LUNATE EPSILON SYMBOL
                fn.Accept(0x03F5);
                break;
            case 0x03B8:
                // GREEK THETA SYMBOL
                fn.Accept(0x03D1);
                // GREEK CAPITAL THETA SYMBOL
                fn.Accept(0x03F4);
                break;
            case 0x03B9:
                // COMBINING GREEK YPOGEGRAMMENI
                fn.Accept(0x0345);
                // GREEK PROSGEGRAMMENI
                fn.Accept(0x1FBE);
                break;
            case 0x03BA:
                // GREEK KAPPA SYMBOL
                fn.Accept(0x03F0);
                break;
            case 0x03BC:
                // MICRO SIGN
                fn.Accept(0x00B5);
                break;
            case 0x03C0:
                // GREEK PI SYMBOL
                fn.Accept(0x03D6);
                break;
            case 0x03C1:
                // GREEK RHO SYMBOL
                fn.Accept(0x03F1);
                break;
            case 0x03C2:
                // GREEK SMALL LETTER SIGMA
                fn.Accept(0x03C3);
                break;
            case 0x03C3:
                // GREEK SMALL LETTER FINAL SIGMA
                fn.Accept(0x03C2);
                break;
            case 0x03C6:
                // GREEK PHI SYMBOL
                fn.Accept(0x03D5);
                break;
            case 0x03C9:
                // OHM SIGN
                fn.Accept(0x2126);
                break;
            case 0x03D0:
                // GREEK SMALL LETTER BETA
                fn.Accept(0x03B2);
                break;
            case 0x03D1:
                // GREEK SMALL LETTER THETA
                fn.Accept(0x03B8);
                // GREEK CAPITAL THETA SYMBOL
                fn.Accept(0x03F4);
                break;
            case 0x03D5:
                // GREEK SMALL LETTER PHI
                fn.Accept(0x03C6);
                break;
            case 0x03D6:
                // GREEK SMALL LETTER PI
                fn.Accept(0x03C0);
                break;
            case 0x03F0:
                // GREEK SMALL LETTER KAPPA
                fn.Accept(0x03BA);
                break;
            case 0x03F1:
                // GREEK SMALL LETTER RHO
                fn.Accept(0x03C1);
                break;
            case 0x03F4:
                // GREEK CAPITAL LETTER THETA
                fn.Accept(0x0398);
                // GREEK THETA SYMBOL
                fn.Accept(0x03D1);
                break;
            case 0x03F5:
                // GREEK SMALL LETTER EPSILON
                fn.Accept(0x03B5);
                break;
            case 0x0412:
                // CYRILLIC SMALL LETTER ROUNDED VE
                fn.Accept(0x1C80);
                break;
            case 0x0414:
                // CYRILLIC SMALL LETTER LONG-LEGGED DE
                fn.Accept(0x1C81);
                break;
            case 0x041E:
                // CYRILLIC SMALL LETTER NARROW O
                fn.Accept(0x1C82);
                break;
            case 0x0421:
                // CYRILLIC SMALL LETTER WIDE ES
                fn.Accept(0x1C83);
                break;
            case 0x0422:
                // CYRILLIC SMALL LETTER TALL TE
                fn.Accept(0x1C84);
                // CYRILLIC SMALL LETTER THREE-LEGGED TE
                fn.Accept(0x1C85);
                break;
            case 0x042A:
                // CYRILLIC SMALL LETTER TALL HARD SIGN
                fn.Accept(0x1C86);
                break;
            case 0x0432:
                // CYRILLIC SMALL LETTER ROUNDED VE
                fn.Accept(0x1C80);
                break;
            case 0x0434:
                // CYRILLIC SMALL LETTER LONG-LEGGED DE
                fn.Accept(0x1C81);
                break;
            case 0x043E:
                // CYRILLIC SMALL LETTER NARROW O
                fn.Accept(0x1C82);
                break;
            case 0x0441:
                // CYRILLIC SMALL LETTER WIDE ES
                fn.Accept(0x1C83);
                break;
            case 0x0442:
                // CYRILLIC SMALL LETTER TALL TE
                fn.Accept(0x1C84);
                // CYRILLIC SMALL LETTER THREE-LEGGED TE
                fn.Accept(0x1C85);
                break;
            case 0x044A:
                // CYRILLIC SMALL LETTER TALL HARD SIGN
                fn.Accept(0x1C86);
                break;
            case 0x0462:
                // CYRILLIC SMALL LETTER TALL YAT
                fn.Accept(0x1C87);
                break;
            case 0x0463:
                // CYRILLIC SMALL LETTER TALL YAT
                fn.Accept(0x1C87);
                break;
            case 0x1C80:
                // CYRILLIC SMALL LETTER VE
                fn.Accept(0x0432);
                break;
            case 0x1C81:
                // CYRILLIC SMALL LETTER DE
                fn.Accept(0x0434);
                break;
            case 0x1C82:
                // CYRILLIC SMALL LETTER O
                fn.Accept(0x043E);
                break;
            case 0x1C83:
                // CYRILLIC SMALL LETTER ES
                fn.Accept(0x0441);
                break;
            case 0x1C84:
                // CYRILLIC SMALL LETTER TE
                fn.Accept(0x0442);
                // CYRILLIC SMALL LETTER THREE-LEGGED TE
                fn.Accept(0x1C85);
                break;
            case 0x1C85:
                // CYRILLIC SMALL LETTER TE
                fn.Accept(0x0442);
                // CYRILLIC SMALL LETTER TALL TE
                fn.Accept(0x1C84);
                break;
            case 0x1C86:
                // CYRILLIC SMALL LETTER HARD SIGN
                fn.Accept(0x044A);
                break;
            case 0x1C87:
                // CYRILLIC SMALL LETTER YAT
                fn.Accept(0x0463);
                break;
            case 0x1C88:
                // CYRILLIC SMALL LETTER MONOGRAPH UK
                fn.Accept(0xA64B);
                break;
            case 0x1E60:
                // LATIN SMALL LETTER LONG S WITH DOT ABOVE
                fn.Accept(0x1E9B);
                break;
            case 0x1E61:
                // LATIN SMALL LETTER LONG S WITH DOT ABOVE
                fn.Accept(0x1E9B);
                break;
            case 0x1E9B:
                // LATIN SMALL LETTER S WITH DOT ABOVE
                fn.Accept(0x1E61);
                break;
            case 0x1E9E: // LATIN CAPITAL LETTER SHARP S
                fn.Accept(0x1DF95); // LATIN SMALL LIGATURE LONG S WITH DESCENDER S
                break;
            case 0x1FBE:
                // COMBINING GREEK YPOGEGRAMMENI
                fn.Accept(0x0345);
                // GREEK SMALL LETTER IOTA
                fn.Accept(0x03B9);
                break;
            case 0x1FD3:
                // GREEK SMALL LETTER IOTA WITH DIALYTIKA AND TONOS
                fn.Accept(0x0390);
                break;
            case 0x1FE3:
                // GREEK SMALL LETTER UPSILON WITH DIALYTIKA AND TONOS
                fn.Accept(0x03B0);
                break;
            case 0x2126:
                // GREEK CAPITAL LETTER OMEGA
                fn.Accept(0x03A9);
                break;
            case 0x212A:
                // LATIN CAPITAL LETTER K
                fn.Accept(0x004B);
                break;
            case 0x212B:
                // LATIN CAPITAL LETTER A WITH RING ABOVE
                fn.Accept(0x00C5);
                break;
            case 0xA64A:
                // CYRILLIC SMALL LETTER UNBLENDED UK
                fn.Accept(0x1C88);
                break;
            case 0xA64B:
                // CYRILLIC SMALL LETTER UNBLENDED UK
                fn.Accept(0x1C88);
                break;
            case 0xFB05:
                // LATIN SMALL LIGATURE ST
                fn.Accept(0xFB06);
                break;
            case 0xFB06:
                // LATIN SMALL LIGATURE LONG S T
                fn.Accept(0xFB05);
                break;
            case 0x1DF95: // LATIN SMALL LIGATURE LONG S WITH DESCENDER S
                fn.Accept(0x00DF); // LATIN SMALL LETTER SHARP S
                fn.Accept(0x1E9E); // LATIN CAPITAL LETTER SHARP S
                break;
        }
    }
}