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
public interface FragmentChecker
{
    public static FragmentChecker EVERYTHING_POSSIBLE = ((word, start, end) => false);
    /// <summary>
    /// Check if the given word range intersects any fragment which is impossible in the current
    /// language. For example, if the word is "aaax", and there are no "aaa" combinations in words
    /// accepted by the spellchecker (but "aax" is valid), then {@code true} can be returned for all
    /// ranges in {@code 0..3}, but not for {@code 3..4}.
    /// 
    /// <p>The implementation must be monotonic: if some range is considered impossible, larger ranges
    /// encompassing it should also produce {@code true}.
    /// </summary>
    /// <param name = "word">the whole word being checked for impossible substrings</param>
    /// <param name = "start">the start of the range in question, inclusive</param>
    /// <param name = "end">the end of the range in question, inclusive, not smaller than {@code start}</param>
    public delegate bool FragmentChecker(ICharSequence word, int start, int end);
}