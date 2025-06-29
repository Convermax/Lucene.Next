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
public interface DictEntries : IReadOnlyList<DictEntry>
{
    /// <summary>
    /// </summary>
    /// <returns>a positive number of dictionary entries with the same word. Most often it's 1 (unless
    ///     there are homonyms). Entries are indexed from 0 to {@code size() - 1} and these indices can
    ///     be passed into other methods of this class.</returns>
    int Size();
    /// <summary>
    /// Same as {@code get(entryIndex).getMorphologicalData()}
    /// </summary>
    string GetMorphologicalData(int entryIndex)
    {
        return this[entryIndex].GetMorphologicalData();
    }

    /// <summary>
    /// Same as {@code get(entryIndex).getMorphologicalValues(key)}
    /// </summary>
    IList<string> GetMorphologicalValues(int entryIndex, string key)
    {
        return this[entryIndex].GetMorphologicalValues(key);
    }
}