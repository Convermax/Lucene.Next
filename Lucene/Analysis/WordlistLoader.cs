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

namespace Lucene.Analysis;
public class WordlistLoader
{
    private static readonly int INITIAL_CAPACITY = 16;
    /// <summary>
    /// no instance
    /// </summary>
    private WordlistLoader()
    {
    }

    /// <summary>
    /// Reads lines from a Reader and adds every non-blank line as an entry to a CharArraySet (omitting
    /// leading and trailing whitespace). Every line of the Reader should contain only one word. The
    /// words need to be in lowercase if you make use of an Analyzer which uses LowerCaseFilter (like
    /// StandardAnalyzer).
    /// </summary>
    /// <param name = "reader">Reader containing the wordlist</param>
    /// <param name = "result">the {@link CharArraySet} to fill with the readers words</param>
    /// <returns>the given {@link CharArraySet} with the reader's words</returns>
    public static CharArraySet GetWordSet(System.IO.TextReader reader, CharArraySet result)
    {
        using (System.IO.TextReader br = GetBufferedReader(reader))
        {
            string word = null;
            while ((word = br.ReadLine()) != null)
            {
                word = word.Trim();
                // skip blank lines
                if (word.IsEmpty())
                    continue;
                result.Add(word);
            }
        }

        return result;
    }

    /// <summary>
    /// Reads lines from a Reader and adds every line as an entry to a CharArraySet (omitting leading
    /// and trailing whitespace). Every line of the Reader should contain only one word. The words need
    /// to be in lowercase if you make use of an Analyzer which uses LowerCaseFilter (like
    /// StandardAnalyzer).
    /// </summary>
    /// <param name = "reader">Reader containing the wordlist</param>
    /// <returns>An unmodifiable {@link CharArraySet} with the reader's words</returns>
    public static CharArraySet GetWordSet(System.IO.TextReader reader)
    {
        return CharArraySet.UnmodifiableSet(GetWordSet(reader, new CharArraySet(INITIAL_CAPACITY, false)));
    }

    /// <summary>
    /// Reads lines from an InputStream with UTF-8 charset and adds every line as an entry to a
    /// CharArraySet (omitting leading and trailing whitespace). Every line of the Reader should
    /// contain only one word. The words need to be in lowercase if you make use of an Analyzer which
    /// uses LowerCaseFilter (like StandardAnalyzer).
    /// </summary>
    /// <param name = "stream">InputStream containing the wordlist</param>
    /// <returns>An unmodifiable {@link CharArraySet} with the reader's words</returns>
    public static CharArraySet GetWordSet(System.IO.Stream stream)
    {
        return GetWordSet(stream, Encoding.UTF8);
    }

    /// <summary>
    /// Reads lines from an InputStream with the given charset and adds every line as an entry to a
    /// CharArraySet (omitting leading and trailing whitespace). Every line of the Reader should
    /// contain only one word. The words need to be in lowercase if you make use of an Analyzer which
    /// uses LowerCaseFilter (like StandardAnalyzer).
    /// </summary>
    /// <param name = "stream">InputStream containing the wordlist</param>
    /// <param name = "charset">Charset of the wordlist</param>
    /// <returns>An unmodifiable {@link CharArraySet} with the reader's words</returns>
    public static CharArraySet GetWordSet(System.IO.Stream stream, Encoding charset)
    {
        return GetWordSet(IOUtils.GetDecodingReader(stream, charset));
    }

    /// <summary>
    /// Reads lines from a Reader and adds every non-blank non-comment line as an entry to a
    /// CharArraySet (omitting leading and trailing whitespace). Every line of the Reader should
    /// contain only one word. The words need to be in lowercase if you make use of an Analyzer which
    /// uses LowerCaseFilter (like StandardAnalyzer).
    /// </summary>
    /// <param name = "reader">Reader containing the wordlist</param>
    /// <param name = "comment">The string representing a comment.</param>
    /// <param name = "result">the {@link CharArraySet} to fill with the readers words</param>
    /// <returns>the given {@link CharArraySet} with the reader's words</returns>
    public static CharArraySet GetWordSet(System.IO.TextReader reader, string comment, CharArraySet result)
    {
        using (System.IO.TextReader br = GetBufferedReader(reader))
        {
            string word = null;
            while ((word = br.ReadLine()) != null)
            {
                if (word.StartsWith(comment, StringComparison.Ordinal) == false)
                {
                    word = word.Trim();
                    // skip blank lines
                    if (word.IsEmpty())
                        continue;
                    result.Add(word);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Reads lines from a Reader and adds every non-comment line as an entry to a CharArraySet
    /// (omitting leading and trailing whitespace). Every line of the Reader should contain only one
    /// word. The words need to be in lowercase if you make use of an Analyzer which uses
    /// LowerCaseFilter (like StandardAnalyzer).
    /// </summary>
    /// <param name = "reader">Reader containing the wordlist</param>
    /// <param name = "comment">The string representing a comment.</param>
    /// <returns>An unmodifiable CharArraySet with the reader's words</returns>
    public static CharArraySet GetWordSet(System.IO.TextReader reader, string comment)
    {
        return CharArraySet.UnmodifiableSet(GetWordSet(reader, comment, new CharArraySet(INITIAL_CAPACITY, false)));
    }

    /// <summary>
    /// Reads lines from an InputStream with UTF-8 charset and adds every non-comment line as an entry
    /// to a CharArraySet (omitting leading and trailing whitespace). Every line of the Reader should
    /// contain only one word. The words need to be in lowercase if you make use of an Analyzer which
    /// uses LowerCaseFilter (like StandardAnalyzer).
    /// </summary>
    /// <param name = "stream">InputStream in UTF-8 encoding containing the wordlist</param>
    /// <param name = "comment">The string representing a comment.</param>
    /// <returns>An unmodifiable CharArraySet with the reader's words</returns>
    public static CharArraySet GetWordSet(System.IO.Stream stream, string comment)
    {
        return GetWordSet(stream, Encoding.UTF8, comment);
    }

    /// <summary>
    /// Reads lines from an InputStream with the given charset and adds every non-comment line as an
    /// entry to a CharArraySet (omitting leading and trailing whitespace). Every line of the Reader
    /// should contain only one word. The words need to be in lowercase if you make use of an Analyzer
    /// which uses LowerCaseFilter (like StandardAnalyzer).
    /// </summary>
    /// <param name = "stream">InputStream containing the wordlist</param>
    /// <param name = "charset">Charset of the wordlist</param>
    /// <param name = "comment">The string representing a comment.</param>
    /// <returns>An unmodifiable CharArraySet with the reader's words</returns>
    public static CharArraySet GetWordSet(System.IO.Stream stream, Encoding charset, string comment)
    {
        return GetWordSet(IOUtils.GetDecodingReader(stream, charset), comment);
    }

    private static Regex SplitRegex = new Regex("\\s+", RegexOptions.Compiled);
    /// <summary>
    /// Reads stopwords from a stopword list in Snowball format.
    /// 
    /// <p>The snowball format is the following:
    /// 
    /// <ul>
    ///   <li>Lines may contain multiple words separated by whitespace.
    ///   <li>The comment character is the vertical line (&#124;).
    ///   <li>Lines may contain trailing comments.
    /// </ul>
    /// </summary>
    /// <param name = "reader">Reader containing a Snowball stopword list</param>
    /// <param name = "result">the {@link CharArraySet} to fill with the readers words</param>
    /// <returns>the given {@link CharArraySet} with the reader's words</returns>
    public static CharArraySet GetSnowballWordSet(System.IO.TextReader reader, CharArraySet result)
    {
        using (System.IO.TextReader br = GetBufferedReader(reader))
        {
            string line = null;
            while ((line = br.ReadLine()) != null)
            {
                int comment = line.IndexOf('|');
                if (comment >= 0)
                    line = line.SubstringFromTo(0, comment);
                string[] words = SplitRegex.Split(line);
                for (int i = 0; i < words.Length; i++)
                {
                    if (words[i].Length > 0)
                        result.Add(words[i]);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Reads stopwords from a stopword list in Snowball format.
    /// 
    /// <p>The snowball format is the following:
    /// 
    /// <ul>
    ///   <li>Lines may contain multiple words separated by whitespace.
    ///   <li>The comment character is the vertical line (&#124;).
    ///   <li>Lines may contain trailing comments.
    /// </ul>
    /// </summary>
    /// <param name = "reader">Reader containing a Snowball stopword list</param>
    /// <returns>An unmodifiable {@link CharArraySet} with the reader's words</returns>
    public static CharArraySet GetSnowballWordSet(System.IO.TextReader reader)
    {
        return CharArraySet.UnmodifiableSet(GetSnowballWordSet(reader, new CharArraySet(INITIAL_CAPACITY, false)));
    }

    /// <summary>
    /// Reads stopwords from a stopword list in Snowball format.
    /// 
    /// <p>The snowball format is the following:
    /// 
    /// <ul>
    ///   <li>Lines may contain multiple words separated by whitespace.
    ///   <li>The comment character is the vertical line (&#124;).
    ///   <li>Lines may contain trailing comments.
    /// </ul>
    /// </summary>
    /// <param name = "stream">InputStream in UTF-8 encoding containing a Snowball stopword list</param>
    /// <returns>An unmodifiable {@link CharArraySet} with the reader's words</returns>
    public static CharArraySet GetSnowballWordSet(System.IO.Stream stream)
    {
        return GetSnowballWordSet(stream, Encoding.UTF8);
    }

    /// <summary>
    /// Reads stopwords from a stopword list in Snowball format.
    /// 
    /// <p>The snowball format is the following:
    /// 
    /// <ul>
    ///   <li>Lines may contain multiple words separated by whitespace.
    ///   <li>The comment character is the vertical line (&#124;).
    ///   <li>Lines may contain trailing comments.
    /// </ul>
    /// </summary>
    /// <param name = "stream">InputStream containing a Snowball stopword list</param>
    /// <param name = "charset">Charset of the stopword list</param>
    /// <returns>An unmodifiable {@link CharArraySet} with the reader's words</returns>
    public static CharArraySet GetSnowballWordSet(System.IO.Stream stream, Encoding charset)
    {
        return GetSnowballWordSet(IOUtils.GetDecodingReader(stream, charset));
    }

    /// <summary>
    /// Reads a stem dictionary. Each line contains:
    /// 
    /// <pre>word<b>\t</b>stem</pre>
    /// 
    /// (i.e. two tab separated words)
    /// </summary>
    /// <returns>stem dictionary that overrules the stemming algorithm</returns>
    /// <exception cref = "IOException">If there is a low-level I/O error.</exception>
    public static CharArrayMap<string> GetStemDict(System.IO.TextReader reader, CharArrayMap<string> result)
    {
        using (System.IO.TextReader br = GetBufferedReader(reader))
        {
            string line;
            while ((line = br.ReadLine()) != null)
            {
                string[] wordstem = line.Split("\t", 2);
                result.Put(wordstem[0], wordstem[1]);
            }
        }

        return result;
    }

    /// <summary>
    /// Accesses a resource by name and returns the (non comment) lines containing data using the given
    /// character encoding.
    /// 
    /// <p>A comment line is any line that starts with the character "#"
    /// </summary>
    /// <returns>a list of non-blank non-comment lines with whitespace trimmed</returns>
    /// <exception cref = "IOException">If there is a low-level I/O error.</exception>
    public static IList<string> GetLines(System.IO.Stream stream, Encoding charset)
    {
        List<string> lines;
        using (System.IO.TextReader input = GetBufferedReader(IOUtils.GetDecodingReader(stream, charset)))
        {
            lines = new List<string>();
            for (string word = null; (word = input.ReadLine()) != null;)
            {
                // skip initial bom marker
                if (lines.IsEmpty() && word.Length > 0 && word.CharAt(0) == '﻿')
                    word = word.Substring(1);
                // skip comments
                if (word.StartsWith("#", StringComparison.Ordinal))
                    continue;
                word = word.Trim();
                // skip blank lines
                if (word.Length == 0)
                    continue;
                lines.Add(word);
            }

            return lines;
        }
    }

    private static System.IO.TextReader GetBufferedReader(System.IO.TextReader reader)
    {
        return (reader is System.IO.StreamReader br) ? br : reader;
    }
}