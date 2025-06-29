using Lucene.Analysis;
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

namespace Lucene.Analysis.Miscellaneous;
public class CapitalizationFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "capitalization";
    public static readonly string KEEP = "keep";
    public static readonly string KEEP_IGNORE_CASE = "keepIgnoreCase";
    public static readonly string OK_PREFIX = "okPrefix";
    public static readonly string MIN_WORD_LENGTH = "minWordLength";
    public static readonly string MAX_WORD_COUNT = "maxWordCount";
    public static readonly string MAX_TOKEN_LENGTH = "maxTokenLength";
    public static readonly string ONLY_FIRST_WORD = "onlyFirstWord";
    public static readonly string FORCE_FIRST_LETTER = "forceFirstLetter";
    internal CharArraySet keep;
    // for Example: McK
    internal ICollection<char[]> okPrefix = Collections.EmptyList<char[]>();
    // don't modify capitalization for words shorter then this
    internal readonly int minWordLength;
    internal readonly int maxWordCount;
    internal readonly int maxTokenLength;
    internal readonly bool onlyFirstWord;
    // make sure the first letter is capital even if it is in the keep list
    internal readonly bool forceFirstLetter;
    /// <summary>
    /// Creates a new CapitalizationFilterFactory
    /// </summary>
    public CapitalizationFilterFactory(Dictionary<string, string> args) : base(args)
    {
        bool ignoreCase = GetBoolean(args, KEEP_IGNORE_CASE, false);
        HashSet<string> k = GetSet(args, KEEP);
        if (k != null)
        {
            keep = new CharArraySet(10, ignoreCase);
            keep.AddAll(k);
        }

        k = GetSet(args, OK_PREFIX);
        if (k != null)
        {
            okPrefix = new List<char[]>();
            foreach (string item in k)
            {
                okPrefix.Add(item.ToCharArray());
            }
        }

        minWordLength = GetInt(args, MIN_WORD_LENGTH, 0);
        maxWordCount = GetInt(args, MAX_WORD_COUNT, CapitalizationFilter.DEFAULT_MAX_WORD_COUNT);
        maxTokenLength = GetInt(args, MAX_TOKEN_LENGTH, CapitalizationFilter.DEFAULT_MAX_TOKEN_LENGTH);
        onlyFirstWord = GetBoolean(args, ONLY_FIRST_WORD, true);
        forceFirstLetter = GetBoolean(args, FORCE_FIRST_LETTER, true);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CapitalizationFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override CapitalizationFilter Create(TokenStream input)
    {
        return new CapitalizationFilter(input, onlyFirstWord, keep, forceFirstLetter, okPrefix, minWordLength, maxWordCount, maxTokenLength);
    }
}