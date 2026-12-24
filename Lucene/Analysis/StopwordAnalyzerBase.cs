using System.Text;
using Lucene.Util;

namespace Lucene.Analysis;

/// <summary>
/// Base class for Analyzers that need to make use of stopword sets.
/// </summary>
/// <remarks>Since: 3.1</remarks>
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
    /// <param name="stopwords">the stopwords file to load</param>
    /// <returns>a CharArraySet containing the distinct stopwords from the given file</returns>
    /// <exception cref="IOException">if loading the stopwords throws an <see cref="IOException"/></exception>
    protected static CharArraySet LoadStopwordSet(FileSystemInfo stopwords)
    {
        using (StreamReader reader = Files.NewBufferedReader(stopwords, Encoding.UTF8))
        {
            return WordlistLoader.GetWordSet(reader);
        }
    }

    /// <summary>
    /// Creates a CharArraySet from a file.
    /// </summary>
    /// <param name="stopwords">the stopwords reader to load</param>
    /// <returns>a CharArraySet containing the distinct stopwords from the given reader</returns>
    /// <exception cref="IOException">if loading the stopwords throws an <see cref="IOException"/></exception>
    protected static CharArraySet LoadStopwordSet(TextReader stopwords)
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
