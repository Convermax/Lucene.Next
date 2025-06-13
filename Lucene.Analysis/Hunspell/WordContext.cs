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
internal enum WordContext
{
    /// <summary>
    /// non-compound
    /// </summary>
    SIMPLE_WORD,
    /// <summary>
    /// The first root in a word with COMPOUNDFLAG/BEGIN/MIDDLE/END compounding
    /// </summary>
    COMPOUND_BEGIN,
    /// <summary>
    /// A middle root in a word with COMPOUNDFLAG/BEGIN/MIDDLE/END compounding
    /// </summary>
    COMPOUND_MIDDLE,
    /// <summary>
    /// The final root in a word with COMPOUNDFLAG/BEGIN/MIDDLE/END compounding
    /// </summary>
    COMPOUND_END,
    /// <summary>
    /// The final root in a word with COMPOUNDRULE compounding. The difference to {@link #COMPOUND_END}
    /// is that this context doesn't require COMPOUNDFLAG/COMPOUNDEND flags, but allows ONLYINCOMPOUND.
    /// </summary>
    COMPOUND_RULE_END
// --------------------
// TODO enum body members
// boolean isCompound() {
//     return this != SIMPLE_WORD;
// }
// boolean isAffixAllowedWithoutSpecialPermit(boolean isPrefix) {
//     if (isPrefix) {
//         return this == WordContext.COMPOUND_BEGIN;
//     }
//     return this == WordContext.COMPOUND_END || this == WordContext.COMPOUND_RULE_END;
// }
// char requiredFlag(Dictionary dictionary) {
//     switch(this) {
//         case COMPOUND_BEGIN:
//             return dictionary.compoundBegin;
//         case COMPOUND_MIDDLE:
//             return dictionary.compoundMiddle;
//         case COMPOUND_END:
//             return dictionary.compoundEnd;
//         case COMPOUND_RULE_END:
//         case SIMPLE_WORD:
//         default:
//             return Dictionary.FLAG_UNSET;
//     }
// }
// --------------------
}