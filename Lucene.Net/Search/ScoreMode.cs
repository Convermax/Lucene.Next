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
using System.Runtime.CompilerServices;

namespace Lucene.Search;
public enum ScoreMode
{
    /// <summary>
    /// Produced scorers will allow visiting all matches and get their score.
    /// </summary>
     // /**
    //  * Produced scorers will allow visiting all matches and get their score.
    //  */
    // COMPLETE(true, true)
    COMPLETE,
    /// <summary>
    /// Produced scorers will allow visiting all matches but scores won't be available.
    /// </summary>
     // /**
    //  * Produced scorers will allow visiting all matches but scores won't be available.
    //  */
    // COMPLETE_NO_SCORES(true, false)
    COMPLETE_NO_SCORES,
    /// <summary>
    /// Produced scorers will optionally allow skipping over non-competitive hits using the {@link
    /// Scorer#setMinCompetitiveScore(float)} API.
    /// </summary>
     // /**
    //  * Produced scorers will optionally allow skipping over non-competitive hits using the {@link
    //  * Scorer#setMinCompetitiveScore(float)} API.
    //  */
    // TOP_SCORES(false, true)
    TOP_SCORES,
    /// <summary>
    /// ScoreMode for top field collectors that can provide their own iterators, to optionally allow to
    /// skip for non-competitive docs
    /// </summary>
     // /**
    //  * ScoreMode for top field collectors that can provide their own iterators, to optionally allow to
    //  * skip for non-competitive docs
    //  */
    // TOP_DOCS(false, false)
    TOP_DOCS,
    /// <summary>
    /// ScoreMode for top field collectors that can provide their own iterators, to optionally allow to
    /// skip for non-competitive docs. This mode is used when there is a secondary sort by _score.
    /// </summary>
     // /**
    //  * ScoreMode for top field collectors that can provide their own iterators, to optionally allow to
    //  * skip for non-competitive docs. This mode is used when there is a secondary sort by _score.
    //  */
    // TOP_DOCS_WITH_SCORES(false, true)
    TOP_DOCS_WITH_SCORES
// --------------------
// TODO enum body members
// private final boolean needsScores;
// private final boolean isExhaustive;
// ScoreMode(boolean isExhaustive, boolean needsScores) {
//     this.isExhaustive = isExhaustive;
//     this.needsScores = needsScores;
// }
// /**
//  * Whether this {@link ScoreMode} needs to compute scores.
//  */
// public boolean needsScores() {
//     return needsScores;
// }
// /**
//  * Returns {@code true} if for this {@link ScoreMode} it is necessary to process all documents, or
//  * {@code false} if is enough to go through top documents only.
//  */
// public boolean isExhaustive() {
//     return isExhaustive;
// }
// --------------------
}

public static class ScoreModeUtils
{
    private static Dictionary<ScoreMode, (bool needsScores, bool isExhaustive)> PropMap = new Dictionary<ScoreMode, (bool needsScores, bool isExhaustive)>
    {
         { ScoreMode.COMPLETE, (true, true) },
         { ScoreMode.COMPLETE_NO_SCORES, (true, false) },
         {  ScoreMode.TOP_SCORES, (false, true) },
         { ScoreMode.TOP_DOCS, (false, false) },
         {  ScoreMode.TOP_DOCS_WITH_SCORES, (false, true) }
    };
    /**
  * Whether this {@link ScoreMode} needs to compute scores.
  */
    public static bool NeedsScores(this ScoreMode mode)
    {
        return PropMap[mode].needsScores;
    }
    /**
     * Returns {@code true} if for this {@link ScoreMode} it is necessary to process all documents, or
     * {@code false} if is enough to go through top documents only.
     */
    public static bool IsExhaustive(this ScoreMode mode)
    {
        return PropMap[mode].isExhaustive;
    }

}