using System.Text;
using System.Text.RegularExpressions;
using Lucene.Util;

namespace Lucene.Analysis;

/// <summary>
/// Loader for text files that represent a list of stopwords.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="IOUtils">to obtain Reader instances</seealso>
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
    /// <param name="reader">Reader containing the wordlist</param>
    /// <param name="result">the <see cref="CharArraySet"/> to fill with the readers words</param>
    /// <returns>the given <see cref="CharArraySet"/> with the reader's words</returns>
    public static CharArraySet GetWordSet(TextReader reader, CharArraySet result)
    {
        using (TextReader br = GetBufferedReader(reader))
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
    /// <param name="reader">Reader containing the wordlist</param>
    /// <returns>An unmodifiable <see cref="CharArraySet"/> with the reader's words</returns>
    public static CharArraySet GetWordSet(TextReader reader)
    {
        return CharArraySet.UnmodifiableSet(GetWordSet(reader, new CharArraySet(INITIAL_CAPACITY, false)));
    }

    /// <summary>
    /// Reads lines from an InputStream with UTF-8 charset and adds every line as an entry to a
    /// CharArraySet (omitting leading and trailing whitespace). Every line of the Reader should
    /// contain only one word. The words need to be in lowercase if you make use of an Analyzer which
    /// uses LowerCaseFilter (like StandardAnalyzer).
    /// </summary>
    /// <param name="stream">InputStream containing the wordlist</param>
    /// <returns>An unmodifiable <see cref="CharArraySet"/> with the reader's words</returns>
    public static CharArraySet GetWordSet(Stream stream)
    {
        return GetWordSet(stream, Encoding.UTF8);
    }

    /// <summary>
    /// Reads lines from an InputStream with the given charset and adds every line as an entry to a
    /// CharArraySet (omitting leading and trailing whitespace). Every line of the Reader should
    /// contain only one word. The words need to be in lowercase if you make use of an Analyzer which
    /// uses LowerCaseFilter (like StandardAnalyzer).
    /// </summary>
    /// <param name="stream">InputStream containing the wordlist</param>
    /// <param name="charset">Charset of the wordlist</param>
    /// <returns>An unmodifiable <see cref="CharArraySet"/> with the reader's words</returns>
    public static CharArraySet GetWordSet(Stream stream, Encoding charset)
    {
        return GetWordSet(IOUtils.GetDecodingReader(stream, charset));
    }

    /// <summary>
    /// Reads lines from a Reader and adds every non-blank non-comment line as an entry to a
    /// CharArraySet (omitting leading and trailing whitespace). Every line of the Reader should
    /// contain only one word. The words need to be in lowercase if you make use of an Analyzer which
    /// uses LowerCaseFilter (like StandardAnalyzer).
    /// </summary>
    /// <param name="reader">Reader containing the wordlist</param>
    /// <param name="comment">The string representing a comment.</param>
    /// <param name="result">the <see cref="CharArraySet"/> to fill with the readers words</param>
    /// <returns>the given <see cref="CharArraySet"/> with the reader's words</returns>
    public static CharArraySet GetWordSet(TextReader reader, string comment, CharArraySet result)
    {
        using (TextReader br = GetBufferedReader(reader))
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
    public static CharArraySet GetWordSet(TextReader reader, string comment)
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
    public static CharArraySet GetWordSet(Stream stream, string comment)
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
    public static CharArraySet GetWordSet(Stream stream, Encoding charset, string comment)
    {
        return GetWordSet(IOUtils.GetDecodingReader(stream, charset), comment);
    }

    private static Regex SplitRegex = new Regex("\\s+", RegexOptions.Compiled);
    /// <summary>
    /// <para>
    /// Reads stopwords from a stopword list in Snowball format.
    /// </para>
    /// <para>
    /// The snowball format is the following:
    /// </para>
    /// <list type="bullet">
    /// <item><description>Lines may contain multiple words separated by whitespace.</description></item>
    /// <item><description>The comment character is the vertical line (&#124;).</description></item>
    /// <item><description>Lines may contain trailing comments.</description></item>
    /// </list>
    /// </summary>
    /// <param name="reader">Reader containing a Snowball stopword list</param>
    /// <param name="result">the <see cref="CharArraySet"/> to fill with the readers words</param>
    /// <returns>the given <see cref="CharArraySet"/> with the reader's words</returns>
    public static CharArraySet GetSnowballWordSet(TextReader reader, CharArraySet result)
    {
        using (TextReader br = GetBufferedReader(reader))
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
    /// <para>
    /// Reads stopwords from a stopword list in Snowball format.
    /// </para>
    /// <para>
    /// The snowball format is the following:
    /// </para>
    /// <list type="bullet">
    /// <item><description>Lines may contain multiple words separated by whitespace.</description></item>
    /// <item><description>The comment character is the vertical line (&#124;).</description></item>
    /// <item><description>Lines may contain trailing comments.</description></item>
    /// </list>
    /// </summary>
    /// <param name="reader">Reader containing a Snowball stopword list</param>
    /// <returns>An unmodifiable <see cref="CharArraySet"/> with the reader's words</returns>
    public static CharArraySet GetSnowballWordSet(TextReader reader)
    {
        return CharArraySet.UnmodifiableSet(GetSnowballWordSet(reader, new CharArraySet(INITIAL_CAPACITY, false)));
    }

    /// <summary>
    /// <para>
    /// Reads stopwords from a stopword list in Snowball format.
    /// </para>
    /// <para>
    /// The snowball format is the following:
    /// </para>
    /// <list type="bullet">
    /// <item><description>Lines may contain multiple words separated by whitespace.</description></item>
    /// <item><description>The comment character is the vertical line (&#124;).</description></item>
    /// <item><description>Lines may contain trailing comments.</description></item>
    /// </list>
    /// </summary>
    /// <param name="stream">InputStream in UTF-8 encoding containing a Snowball stopword list</param>
    /// <returns>An unmodifiable <see cref="CharArraySet"/> with the reader's words</returns>
    public static CharArraySet GetSnowballWordSet(Stream stream)
    {
        return GetSnowballWordSet(stream, Encoding.UTF8);
    }

    /// <summary>
    /// <para>
    /// Reads stopwords from a stopword list in Snowball format.
    /// </para>
    /// <para>
    /// The snowball format is the following:
    /// </para>
    /// <list type="bullet">
    /// <item><description>Lines may contain multiple words separated by whitespace.</description></item>
    /// <item><description>The comment character is the vertical line (&#124;).</description></item>
    /// <item><description>Lines may contain trailing comments.</description></item>
    /// </list>
    /// </summary>
    /// <param name="stream">InputStream containing a Snowball stopword list</param>
    /// <param name="charset">Charset of the stopword list</param>
    /// <returns>An unmodifiable <see cref="CharArraySet"/> with the reader's words</returns>
    public static CharArraySet GetSnowballWordSet(Stream stream, Encoding charset)
    {
        return GetSnowballWordSet(IOUtils.GetDecodingReader(stream, charset));
    }

    /// <summary>
    /// Reads a stem dictionary. Each line contains:
    ///
    /// <code>
    /// word&lt;b&gt;\t&lt;/b&gt;stem
    /// </code>
    ///
    /// (i.e. two tab separated words)
    /// </summary>
    /// <returns>stem dictionary that overrules the stemming algorithm</returns>
    /// <exception cref="IOException">If there is a low-level I/O error.</exception>
    public static CharArrayMap<string> GetStemDict(TextReader reader, CharArrayMap<string> result)
    {
        using (TextReader br = GetBufferedReader(reader))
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
    /// <para>
    /// Accesses a resource by name and returns the (non comment) lines containing data using the given
    /// character encoding.
    /// </para>
    /// <para>
    /// A comment line is any line that starts with the character "#"
    /// </para>
    /// </summary>
    /// <returns>a list of non-blank non-comment lines with whitespace trimmed</returns>
    /// <exception cref="IOException">If there is a low-level I/O error.</exception>
    public static IList<string> GetLines(Stream stream, Encoding charset)
    {
        List<string> lines;
        using (TextReader input = GetBufferedReader(IOUtils.GetDecodingReader(stream, charset)))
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

    private static TextReader GetBufferedReader(TextReader reader)
    {
        return (reader is StreamReader br) ? br : reader;
    }
}
