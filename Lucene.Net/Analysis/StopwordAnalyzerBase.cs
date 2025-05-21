using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Analysis;
public abstract class StopwordAnalyzerBase : Analyzer
{
    /// <summary>
    /// An immutable stopword set
    /// </summary>
    protected readonly CharArraySet stopwords;
    /// <summary>
    /// Returns the analyzer's stopword set or an empty set if the analyzer has no stopwords
    /// </summary>
    /// <returns>the analyzer's stopword set or an empty set if the analyzer has no stopwords</returns>
    public virtual CharArraySet GetStopwordSet()
    {
        return stopwords;
    }

    /// <summary>
    /// Creates a new instance initialized with the given stopword set
    /// </summary>
    /// <param name = "stopwords">the analyzer's stopword set</param>
    protected StopwordAnalyzerBase(CharArraySet stopwords)
    {
        // analyzers should use char array set for stopwords!
        this.stopwords = stopwords == null ? CharArraySet.EMPTY_SET : CharArraySet.UnmodifiableSet(CharArraySet.Copy(stopwords));
    }

    /// <summary>
    /// Creates a new Analyzer with an empty stopword set
    /// </summary>
    protected StopwordAnalyzerBase() : this(null)
    {
    }

    /// <summary>
    /// Creates a CharArraySet from a path.
    /// </summary>
    /// <param name = "stopwords">the stopwords file to load</param>
    /// <returns>a CharArraySet containing the distinct stopwords from the given file</returns>
    /// <exception cref = "IOException">if loading the stopwords throws an {@link IOException}</exception>
    protected static CharArraySet LoadStopwordSet(System.IO.DirectoryInfo stopwords)
    {
        using (System.IO.TextReader reader = Files.NewBufferedReader(stopwords, StandardCharsets.UTF_8))
        {
            return WordlistLoader.GetWordSet(reader);
        }
    }

    /// <summary>
    /// Creates a CharArraySet from a file.
    /// </summary>
    /// <param name = "stopwords">the stopwords reader to load</param>
    /// <returns>a CharArraySet containing the distinct stopwords from the given reader</returns>
    /// <exception cref = "IOException">if loading the stopwords throws an {@link IOException}</exception>
    protected static CharArraySet LoadStopwordSet(System.IO.TextReader stopwords)
    {
        try
        {
            return WordlistLoader.GetWordSet(stopwords);
        }
        finally
        {
            IOUtils.Dispose(stopwords);
        }
    }
}