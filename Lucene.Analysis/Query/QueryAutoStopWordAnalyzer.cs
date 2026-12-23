using Lucene.Analysis;
using Lucene.Index;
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

namespace Lucene.Analysis.Query;
public sealed class QueryAutoStopWordAnalyzer : AnalyzerWrapper
{
    private readonly Analyzer @delegate;
    private readonly Dictionary<string, HashSet<string>> stopWordsPerField = new Dictionary<string, HashSet<string>>();
    // The default maximum percentage (40%) of index documents which
    // can contain a term, after which the term is considered to be a stop word.
    public static readonly float defaultMaxDocFreqPercent = 0.4F;
    /// <summary>
    /// Creates a new QueryAutoStopWordAnalyzer with stopwords calculated for all indexed fields from
    /// terms with a document frequency percentage greater than {@link #defaultMaxDocFreqPercent}
    /// </summary>
    /// <param name = "delegate">Analyzer whose TokenStream will be filtered</param>
    /// <param name = "indexReader">IndexReader to identify the stopwords from</param>
    /// <exception cref = "IOException">Can be thrown while reading from the IndexReader</exception>
    public QueryAutoStopWordAnalyzer(Analyzer @delegate, IndexReader indexReader) : this(@delegate, indexReader, defaultMaxDocFreqPercent)
    {
    }

    /// <summary>
    /// Creates a new QueryAutoStopWordAnalyzer with stopwords calculated for all indexed fields from
    /// terms with a document frequency greater than the given maxDocFreq
    /// </summary>
    /// <param name = "delegate">Analyzer whose TokenStream will be filtered</param>
    /// <param name = "indexReader">IndexReader to identify the stopwords from</param>
    /// <param name = "maxDocFreq">Document frequency terms should be above in order to be stopwords</param>
    /// <exception cref = "IOException">Can be thrown while reading from the IndexReader</exception>
    public QueryAutoStopWordAnalyzer(Analyzer @delegate, IndexReader indexReader, int maxDocFreq) : this(@delegate, indexReader, FieldInfos.GetIndexedFields(indexReader), maxDocFreq)
    {
    }

    /// <summary>
    /// Creates a new QueryAutoStopWordAnalyzer with stopwords calculated for all indexed fields from
    /// terms with a document frequency percentage greater than the given maxPercentDocs
    /// </summary>
    /// <param name = "delegate">Analyzer whose TokenStream will be filtered</param>
    /// <param name = "indexReader">IndexReader to identify the stopwords from</param>
    /// <param name = "maxPercentDocs">The maximum percentage (between 0.0 and 1.0) of index documents which
    ///     contain a term, after which the word is considered to be a stop word</param>
    /// <exception cref = "IOException">Can be thrown while reading from the IndexReader</exception>
    public QueryAutoStopWordAnalyzer(Analyzer @delegate, IndexReader indexReader, float maxPercentDocs) : this(@delegate, indexReader, FieldInfos.GetIndexedFields(indexReader), maxPercentDocs)
    {
    }

    /// <summary>
    /// Creates a new QueryAutoStopWordAnalyzer with stopwords calculated for the given selection of
    /// fields from terms with a document frequency percentage greater than the given maxPercentDocs
    /// </summary>
    /// <param name = "delegate">Analyzer whose TokenStream will be filtered</param>
    /// <param name = "indexReader">IndexReader to identify the stopwords from</param>
    /// <param name = "fields">Selection of fields to calculate stopwords for</param>
    /// <param name = "maxPercentDocs">The maximum percentage (between 0.0 and 1.0) of index documents which
    ///     contain a term, after which the word is considered to be a stop word</param>
    /// <exception cref = "IOException">Can be thrown while reading from the IndexReader</exception>
    public QueryAutoStopWordAnalyzer(Analyzer @delegate, IndexReader indexReader, ICollection<string> fields, float maxPercentDocs) : this(@delegate, indexReader, fields, (int)((indexReader.NumDocs() * maxPercentDocs)))
    {
    }

    /// <summary>
    /// Creates a new QueryAutoStopWordAnalyzer with stopwords calculated for the given selection of
    /// fields from terms with a document frequency greater than the given maxDocFreq
    /// </summary>
    /// <param name = "delegate">Analyzer whose TokenStream will be filtered</param>
    /// <param name = "indexReader">IndexReader to identify the stopwords from</param>
    /// <param name = "fields">Selection of fields to calculate stopwords for</param>
    /// <param name = "maxDocFreq">Document frequency terms should be above in order to be stopwords</param>
    /// <exception cref = "IOException">Can be thrown while reading from the IndexReader</exception>
    public QueryAutoStopWordAnalyzer(Analyzer @delegate, IndexReader indexReader, ICollection<string> fields, int maxDocFreq) : base(@delegate.GetReuseStrategy())
    {
        this.@delegate = @delegate;
        foreach (string field in fields)
        {
            HashSet<string> stopWords = new HashSet<string>();
            Terms terms = MultiTerms.GetTerms(indexReader, field);
            CharsRefBuilder spare = new CharsRefBuilder();
            if (terms != null)
            {
                Lucene.Index.TermsEnum te = terms.GetEnumerator();
                BytesRef text;
                while ((text = te.Next()) != null)
                {
                    if (te.DocFreq() > maxDocFreq)
                    {
                        spare.CopyUTF8Bytes(text);
                        stopWords.Add(spare.ToString());
                    }
                }
            }

            stopWordsPerField.Put(field, stopWords);
        }
    }

    protected override Analyzer GetWrappedAnalyzer(string fieldName)
    {
        return @delegate;
    }

    protected override TokenStreamComponents WrapComponents(string fieldName, TokenStreamComponents components)
    {
        if (!stopWordsPerField.TryGetValue(fieldName, out HashSet<string>? stopWords) || stopWords == null)
        {
            return components;
        }

        StopFilter stopFilter = new StopFilter(components.GetTokenStream(), new CharArraySet(stopWords, false));
        return new TokenStreamComponents(components.GetSource(), stopFilter);
    }

    /// <summary>
    /// Provides information on which stop words have been identified for a field
    /// </summary>
    /// <param name = "fieldName">The field for which stop words identified in "addStopWords" method calls will
    ///     be returned</param>
    /// <returns>the stop words identified for a field</returns>
    public string[] GetStopWords(string fieldName)
    {
        return stopWordsPerField.TryGetValue(fieldName, out HashSet<string>? stopWords) && stopWords != null ? stopWords.ToArray() : new string[0];
    }

    /// <summary>
    /// Provides information on which stop words have been identified for all fields
    /// </summary>
    /// <returns>the stop words (as terms)</returns>
    public Term[] GetStopWords()
    {
        IList<Term> allStopWords = new List<Term>();
        foreach (KeyValuePair<string, HashSet<string>> entry in stopWordsPerField.EntrySet())
        {
            string field = entry.GetKey();
            HashSet<string> stopWords = entry.GetValue();
            foreach (string text in stopWords)
            {
                allStopWords.Add(new Term(field, text));
            }
        }

        return allStopWords.ToArray();
    }
}