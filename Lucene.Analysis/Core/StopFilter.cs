using Lucene.Analysis;
using Lucene.Util;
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

namespace Lucene.Analysis.Core;
[IgnoreRandomChains(reason: "clones of core's filters")]
public sealed class StopFilter : org.apache.lucene.analysis.StopFilter
{
    /// <summary>
    /// Constructs a filter which removes words from the input TokenStream that are named in the Set.
    /// </summary>
    /// <param name = "in">Input stream</param>
    /// <param name = "stopWords">A {@link CharArraySet} representing the stopwords.</param>
    /// <remarks>@see#makeStopSet(java.lang.String...)</remarks>
    public StopFilter(TokenStream @in, CharArraySet stopWords) : base(@in, stopWords)
    {
    }
}