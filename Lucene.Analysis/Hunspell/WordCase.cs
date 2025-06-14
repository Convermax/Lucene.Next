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

namespace Lucene.Analysis.Hunspell;
internal enum WordCase
{
    /// <summary>
    /// e.g. WORD
    /// </summary>
    UPPER,
    /// <summary>
    /// e.g. Word
    /// </summary>
    TITLE,
    /// <summary>
    /// e.g. word
    /// </summary>
    LOWER,
    /// <summary>
    /// e.g. WoRd or wOrd
    /// </summary>
    MIXED,
    /// <summary>
    /// e.g "-" or "/" or "42"
    /// </summary>
    NEUTRAL
// --------------------
// TODO enum body members
// static WordCase caseOf(char[] word, int length) {
//     CharCase startCase = charCase(word[0]);
//     boolean seenUpper = false;
//     boolean seenLower = false;
//     for (int i = 1; i < length; i++) {
//         CharCase cc = charCase(word[i]);
//         seenUpper = seenUpper || cc == CharCase.UPPER;
//         seenLower = seenLower || cc == CharCase.LOWER;
//         if (seenUpper && seenLower)
//             break;
//     }
//     return get(startCase, seenUpper, seenLower);
// }
// static WordCase caseOf(ICharSequence word) {
//     return caseOf(word, word.length());
// }
// static WordCase caseOf(ICharSequence word, int length) {
//     CharCase startCase = charCase(word.charAt(0));
//     boolean seenUpper = false;
//     boolean seenLower = false;
//     for (int i = 1; i < length; i++) {
//         CharCase cc = charCase(word.charAt(i));
//         seenUpper = seenUpper || cc == CharCase.UPPER;
//         seenLower = seenLower || cc == CharCase.LOWER;
//         if (seenUpper && seenLower)
//             break;
//     }
//     return get(startCase, seenUpper, seenLower);
// }
// private static WordCase get(CharCase startCase, boolean seenUpper, boolean seenLower) {
//     if (seenLower && seenUpper)
//         return MIXED;
//     switch(startCase) {
//         case LOWER:
//             return seenUpper ? MIXED : LOWER;
//         case UPPER:
//             return !seenLower ? UPPER : TITLE;
//         case NEUTRAL:
//         default:
//             return seenLower ? LOWER : seenUpper ? UPPER : NEUTRAL;
//     }
// }
// private static CharCase charCase(char c) {
//     if (Character.isUpperCase(c)) {
//         return CharCase.UPPER;
//     }
//     if (Character.isLowerCase(c) && Character.toUpperCase(c) != c) {
//         return CharCase.LOWER;
//     }
//     return CharCase.NEUTRAL;
// }
// private enum CharCase {
// 
//     UPPER, LOWER, NEUTRAL
// }
// --------------------
}