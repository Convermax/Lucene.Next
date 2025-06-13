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

namespace Lucene.Analysis.Compound.Hyphenation;
public interface PatternConsumer
{
    /// <summary>
    /// Add a character class. A character class defines characters that are considered equivalent for
    /// the purpose of hyphenation (e.g. "aA"). It usually means to ignore case.
    /// </summary>
    /// <param name = "chargroup">character group</param>
    void AddClass(string chargroup);
    /// <summary>
    /// Add a hyphenation exception. An exception replaces the result obtained by the algorithm for
    /// cases for which this fails or the user wants to provide his own hyphenation. A hyphenatedword
    /// is a vector of alternating String's and {@link Hyphen Hyphen} instances
    /// </summary>
    void AddException(string word, List<object> hyphenatedword);
    /// <summary>
    /// Add hyphenation patterns.
    /// </summary>
    /// <param name = "pattern">the pattern</param>
    /// <param name = "values">interletter values expressed as a string of digit characters.</param>
    void AddPattern(string pattern, string values);
}