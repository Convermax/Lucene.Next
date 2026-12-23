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
using System.Runtime.InteropServices;
using System.Globalization;

namespace Lucene.Analysis;
public abstract class AbstractAnalysisFactory
{
    public static readonly string LUCENE_MATCH_VERSION_PARAM = "luceneMatchVersion";
    /// <summary>
    /// The original args, before any processing
    /// </summary>
    private readonly IDictionary<string, string> originalArgs;
    /// <summary>
    /// the luceneVersion arg
    /// </summary>
    protected readonly Lucene.Util.Version luceneMatchVersion;
    /// <summary>
    /// whether the luceneMatchVersion arg is explicitly specified in the serialized schema
    /// </summary>
    private bool isExplicitLuceneMatchVersion = false;
    /// <summary>
    /// This default ctor is required to be implemented by all subclasses because of service loader
    /// (SPI) specification, but it is never called by Lucene.
    /// 
    /// <p>Subclass ctors should call: {@code throw defaultCtorException();}
    /// </summary>
    /// <exception cref = "UnsupportedOperationException">if invoked</exception>
    /// <remarks>
    /// @see#defaultCtorException()
    /// @see#AbstractAnalysisFactory(Map)
    /// </remarks>
    protected AbstractAnalysisFactory()
    {
        throw DefaultCtorException();
    }

    /// <summary>
    /// Helper method to be called from mandatory default constructor of all subclasses to make {@link
    /// ServiceLoader} happy.
    /// 
    /// <p>Should be used in subclass ctors like: {@code throw defaultCtorException();}
    /// </summary>
    /// <remarks>@see#AbstractAnalysisFactory()</remarks>
    protected static Exception DefaultCtorException()
    {
        return new NotSupportedException("Analysis factories cannot be instantiated without arguments. " + "Use applicable factory methods of TokenizerFactory, CharFilterFactory, or TokenFilterFactory.");
    }

    /// <summary>
    /// Initialize this factory via a set of key-value pairs.
    /// </summary>
    protected AbstractAnalysisFactory(IDictionary<string, string> args)
    {
        originalArgs = Map.CopyOf(args);
        string version = Get(args, LUCENE_MATCH_VERSION_PARAM);
        if (version == null)
        {
            luceneMatchVersion = Util.Version.LATEST;
        }
        else
        {
            try
            {
                luceneMatchVersion = Util.Version.ParseLeniently(version);
            }
            catch (ParseException pe)
            {
                throw new ArgumentException("AbstractAnalysisFactory", pe);
            }
        }

        // consume the class arg
        args.Remove(CLASS_NAME);
        // consume the spi arg
        args.Remove(SPI_NAME);
    }

    public IDictionary<string, string> GetOriginalArgs()
    {
        return originalArgs;
    }

    public Lucene.Util.Version GetLuceneMatchVersion()
    {
        return this.luceneMatchVersion;
    }

    public virtual string Require(Dictionary<string, string> args, string name)
    {
        string s = args.RemoveAt(name);
        if (s == null)
        {
            throw new ArgumentException("Configuration Error: missing parameter '" + name + "'");
        }

        return s;
    }

    public virtual string Require(Dictionary<string, string> args, string name, ICollection<string> allowedValues)
    {
        return Require(args, name, allowedValues, true);
    }

    public virtual string Require(Dictionary<string, string> args, string name, ICollection<string> allowedValues, bool caseSensitive)
    {
        string s = args.RemoveAt(name);
        if (s == null)
        {
            throw new ArgumentException("Configuration Error: missing parameter '" + name + "'");
        }
        else
        {
            foreach (string allowedValue in allowedValues)
            {
                if (caseSensitive)
                {
                    if (s.Equals(allowedValue))
                    {
                        return s;
                    }
                }
                else
                {
                    if (s.EqualsIgnoreCase(allowedValue))
                    {
                        return s;
                    }
                }
            }

            throw new ArgumentException("Configuration Error: '" + name + "' value must be one of " + allowedValues);
        }
    }

    public virtual string Get(IDictionary<string, string> args, string name)
    {
        // defaultVal = null
        return args.RemoveAt(name);
    }

    public virtual string Get(Dictionary<string, string> args, string name, string defaultVal)
    {
        string s = args.RemoveAt(name);
        return s == null ? defaultVal : s;
    }

    public virtual string Get(Dictionary<string, string> args, string name, ICollection<string> allowedValues)
    {
        // defaultVal = null
        return Get(args, name, allowedValues, null);
    }

    public virtual string Get(Dictionary<string, string> args, string name, ICollection<string> allowedValues, string defaultVal)
    {
        return Get(args, name, allowedValues, defaultVal, true);
    }

    public virtual string Get(Dictionary<string, string> args, string name, ICollection<string> allowedValues, string defaultVal, bool caseSensitive)
    {
        string s = args.RemoveAt(name);
        if (s == null)
        {
            return defaultVal;
        }
        else
        {
            foreach (string allowedValue in allowedValues)
            {
                if (caseSensitive)
                {
                    if (s.Equals(allowedValue))
                    {
                        return s;
                    }
                }
                else
                {
                    if (s.EqualsIgnoreCase(allowedValue))
                    {
                        return s;
                    }
                }
            }

            throw new ArgumentException("Configuration Error: '" + name + "' value must be one of " + allowedValues);
        }
    }

    protected int RequireInt(Dictionary<string, string> args, string name)
    {
        return int.Parse(Require(args, name), CultureInfo.InvariantCulture);
    }

    protected int GetInt(Dictionary<string, string> args, string name, int defaultVal)
    {
        string? s = args.RemoveAt(name);
        return s == null ? defaultVal : int.Parse(s, CultureInfo.InvariantCulture);
    }

    protected bool RequireBoolean(Dictionary<string, string> args, string name)
    {
        return bool.Parse(Require(args, name));
    }

    protected bool GetBoolean(Dictionary<string, string> args, string name, bool defaultVal)
    {
        string? s = args.RemoveAt(name);
        return s == null ? defaultVal : bool.Parse(s);
    }

    protected float RequireFloat(Dictionary<string, string> args, string name)
    {
        return float.Parse(Require(args, name), System.Globalization.CultureInfo.InvariantCulture);
    }

    protected float GetFloat(Dictionary<string, string> args, string name, float defaultVal)
    {
        string s = args.RemoveAt(name);
        return s == null ? defaultVal : float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    }

    public virtual char RequireChar(Dictionary<string, string> args, string name)
    {
        return Require(args, name).CharAt(0);
    }

    public virtual char GetChar(Dictionary<string, string> args, string name, char defaultValue)
    {
        string s = args.RemoveAt(name);
        if (s == null)
        {
            return defaultValue;
        }
        else
        {
            if (s.Length != 1)
            {
                throw new ArgumentException(name + " should be a char. \"" + s + "\" is invalid");
            }
            else
            {
                return s.CharAt(0);
            }
        }
    }

    private static readonly Regex ITEM_PATTERN = new Regex("[^,\\s]+", RegexOptions.Compiled);
    /// <summary>
    /// Returns whitespace- and/or comma-separated set of values, or null if none are found
    /// </summary>
    public virtual HashSet<string> GetSet(Dictionary<string, string> args, string name)
    {
        string s = args.RemoveAt(name);
        if (s == null)
        {
            return null;
        }
        else
        {
            HashSet<string> set = null;
            Matcher matcher = ITEM_PATTERN.Matcher(s);
            if (matcher.Find())
            {
                set = new HashSet<string>();
                set.Add(matcher.Group(0));
                while (matcher.Find())
                {
                    set.Add(matcher.Group(0));
                }
            }

            return set;
        }
    }

    /// <summary>
    /// Compiles a pattern for the value of the specified argument key <code>name</code>
    /// </summary>
    protected Regex GetPattern(Dictionary<string, string> args, string name)
    {
        try
        {
            return new Regex(Require(args, name), RegexOptions.Compiled);
        }
        catch (Exception e) when (e is PatternSyntaxException or RegexParseException)
        {
            throw new ArgumentException("Configuration Error: '" + name + "' can not be parsed in " + this.GetType().GetSimpleName(), e);
        }
    }

    /// <summary>
    /// Returns as {@link CharArraySet} from wordFiles, which can be a comma-separated list of
    /// filenames
    /// </summary>
    protected CharArraySet GetWordSet(ResourceLoader loader, string wordFiles, bool ignoreCase)
    {
        IList<string> files = SplitFileNames(wordFiles);
        CharArraySet words = null;
        if (files.Count > 0)
        {
            // default stopwords list has 35 or so words, but maybe don't make it that
            // big to start
            words = new CharArraySet(files.Count * 10, ignoreCase);
            foreach (string file in files)
            {
                IList<string> wlist = GetLines(loader, file.Trim());
                words.AddAll(StopFilter.MakeStopSet(wlist, ignoreCase));
            }
        }

        return words;
    }

    /// <summary>
    /// Returns the resource's lines (with content treated as UTF-8)
    /// </summary>
    protected IList<string> GetLines(ResourceLoader loader, string resource)
    {
        return WordlistLoader.GetLines(loader.OpenResource(resource), Encoding.UTF8);
    }

    /// <summary>
    /// same as {@link #getWordSet(ResourceLoader, String, boolean)}, except the input is in snowball
    /// format.
    /// </summary>
    protected CharArraySet GetSnowballWordSet(ResourceLoader loader, string wordFiles, bool ignoreCase)
    {
        IList<string> files = SplitFileNames(wordFiles);
        CharArraySet words = null;
        if (files.Count > 0)
        {
            // default stopwords list has 35 or so words, but maybe don't make it that
            // big to start
            words = new CharArraySet(files.Count * 10, ignoreCase);
            foreach (string file in files)
            {
                var decoder = Encoding.GetEncoding(Encoding.UTF8.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

                //CharsetDecoder decoder = StandardCharsets.UTF_8.NewDecoder().OnMalformedInput(CodingErrorAction.REPORT).OnUnmappableCharacter(CodingErrorAction.REPORT);
                using (System.IO.StreamReader reader = new System.IO.StreamReader(loader.OpenResource(file.Trim()), decoder))
                {
                    WordlistLoader.GetSnowballWordSet(reader, words);
                }
            }
        }

        return words;
    }

    /// <summary>
    /// Splits file names separated by comma character. File names can contain comma characters escaped
    /// by backslash '\'
    /// </summary>
    /// <param name = "fileNames">the string containing file names</param>
    /// <returns>a list of file names with the escaping backslashed removed</returns>
    protected IList<string> SplitFileNames(string fileNames)
    {
        return SplitAt(',', fileNames);
    }

    /// <summary>
    /// Splits a list separated by zero or more given separator characters. List items can contain
    /// comma characters escaped by backslash '\'. Whitespace is NOT trimmed from the returned list
    /// items.
    /// </summary>
    /// <param name = "list">the string containing the split list items</param>
    /// <returns>a list of items with the escaping backslashes removed</returns>
    protected IList<string> SplitAt(char separator, string list)
    {
        if (list == null)
            return Collections.EmptyList<string>();
        IList<string> result = new List<string>();
        var regex = new Regex("(?<!\\\\)[" + separator + "]");
        foreach (string item in regex.Split(list))
        {
            result.Add(item.ReplaceAll("\\\\(?=[" + separator + "])", ""));
        }

        return result;
    }

    private static readonly string CLASS_NAME = "class";
    private static readonly string SPI_NAME = "name";
    /// <summary>
    /// </summary>
    /// <returns>the string used to specify the concrete class name in a serialized representation: the
    ///     class arg. If the concrete class name was not specified via a class arg, returns {@code
    ///     getClass().getName()}.</returns>
    public virtual string GetClassArg()
    {
        if (null != originalArgs)
        {
            string className = originalArgs.GetOrDefault(CLASS_NAME, null);
            if (null != className)
            {
                return className;
            }
        }

        return GetType().GetName();
    }

    public virtual bool IsExplicitLuceneMatchVersion()
    {
        return isExplicitLuceneMatchVersion;
    }

    public virtual void SetExplicitLuceneMatchVersion(bool isExplicitLuceneMatchVersion)
    {
        this.isExplicitLuceneMatchVersion = isExplicitLuceneMatchVersion;
    }
}