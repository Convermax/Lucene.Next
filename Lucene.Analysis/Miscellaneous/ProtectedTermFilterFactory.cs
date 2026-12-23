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

namespace Lucene.Analysis.Miscellaneous;
public class ProtectedTermFilterFactory : ConditionalTokenFilterFactory
{
    public static readonly string NAME = "protectedTerm";
    public static readonly string PROTECTED_TERMS = "protected";
    public static readonly char FILTER_ARG_SEPARATOR = '.';
    public static readonly char FILTER_NAME_ID_SEPARATOR = '-';
    private readonly string termFiles;
    private readonly bool ignoreCase;
    private readonly string wrappedFilters;
    private CharArraySet protectedTerms;
    public ProtectedTermFilterFactory(Dictionary<string, string> args) : base(args)
    {
        termFiles = Require(args, PROTECTED_TERMS);
        ignoreCase = GetBoolean(args, "ignoreCase", false);
        wrappedFilters = Get(args, "wrappedFilters");
        if (wrappedFilters != null)
        {
            HandleWrappedFilterArgs(args);
        }

        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args.MapToString());
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ProtectedTermFilterFactory()
    {
        throw DefaultCtorException();
    }

    private void HandleWrappedFilterArgs(Dictionary<string, string> args)
    {
        LinkedHashMap<string, Dictionary<string, string>> wrappedFilterArgs = new LinkedHashMap<string, Dictionary<string, string>>();
        SplitAt(',', wrappedFilters).ForEach(((filterName) =>
        {
            // Format: SPIname[-id]
            // Treat case-insensitively
            filterName = filterName.Trim().ToLowerCase(Locale.ROOT);
            if (wrappedFilterArgs.ContainsKey(filterName))
            {
                throw new ArgumentException("wrappedFilters contains duplicate '" + filterName + "'. Add unique '-id' suffixes (stripped prior to SPI lookup).");
            }

            wrappedFilterArgs.Put(filterName, new Dictionary<string, string>());
        }));
        var toRemove = new List<string>();
        for (IEnumerator<KeyValuePair<string, string>> iterator = args.EntrySet().GetEnumerator(); iterator.MoveNext();)
        {
            KeyValuePair<string, string> entry = iterator.Current;
            string filterArgKey = entry.GetKey();
            string argValue = entry.GetValue();
            IList<string> splitKey = SplitAt(FILTER_ARG_SEPARATOR, filterArgKey); // Format: filterName.argKey
            if (splitKey.Count == 2)
            {
                // Skip if no slash
                string filterName = splitKey[0].ToLowerCase(Locale.ROOT);
                if (wrappedFilterArgs.ContainsKey(filterName))
                {
                    // Skip if not in "wrappedFilter" arg
                    Dictionary<string, string> filterArgs = wrappedFilterArgs.ComputeIfAbsent(filterName, ((_) => new Dictionary<string, string>()));
                    string argKey = splitKey[1];
                    filterArgs.Put(argKey, argValue); // argKey is guaranteed unique, don't need to check for duplicates
                    toRemove.Add(entry.Key);
                    //iterator.Remove();
                }
            }
        }
        foreach(var item in toRemove)
        {
            args.Remove(item);
        }

        if (args.IsEmpty())
        {
            PopulateInnerFilters(wrappedFilterArgs);
        }
    }

    private void PopulateInnerFilters(LinkedHashMap<string, Dictionary<string, string>> wrappedFilterArgs)
    {
        IList<TokenFilterFactory> innerFilters = new List<TokenFilterFactory>();
        wrappedFilterArgs.ForEach(((filterName, filterArgs) =>
        {
            // Format: SPIname[-id]
            int idSuffixPos = filterName.IndexOf(FILTER_NAME_ID_SEPARATOR);
            if (idSuffixPos != -1)
            {
                // Strip '-id' suffix, if any, prior to SPI lookup
                filterName = filterName.Substring(0, idSuffixPos);
            }

            innerFilters.Add(TokenFilterFactory.ForName(filterName, filterArgs));
        }));
        SetInnerFilters(innerFilters);
    }

    public virtual bool IsIgnoreCase()
    {
        return ignoreCase;
    }

    public virtual CharArraySet GetProtectedTerms()
    {
        return protectedTerms;
    }

    protected override ConditionalTokenFilter Create(TokenStream input, Func<TokenStream, TokenStream> inner)
    {
        return new ProtectedTermFilter(protectedTerms, input, inner);
    }

    protected override void DoInform(ResourceLoader loader)
    {
        protectedTerms = GetWordSet(loader, termFiles, ignoreCase);
    }
}