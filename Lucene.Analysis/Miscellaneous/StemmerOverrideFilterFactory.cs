using Lucene.Analysis;
using static Lucene.Analysis.Miscellaneous.StemmerOverrideFilter;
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
public class StemmerOverrideFilterFactory : TokenFilterFactory, ResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "stemmerOverride";
    private StemmerOverrideMap dictionary;
    private readonly string dictionaryFiles;
    private readonly bool ignoreCase;
    /// <summary>
    /// Creates a new StemmerOverrideFilterFactory
    /// </summary>
    public StemmerOverrideFilterFactory(Dictionary<string, string> args) : base(args)
    {
        dictionaryFiles = Get(args, "dictionary");
        ignoreCase = GetBoolean(args, "ignoreCase", false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public StemmerOverrideFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(ResourceLoader loader)
    {
        if (dictionaryFiles != null)
        {
            IList<string> files = SplitFileNames(dictionaryFiles);
            if (files.Count > 0)
            {
                StemmerOverrideFilter.Builder builder = new StemmerOverrideFilter.Builder(ignoreCase);
                foreach (string file in files)
                {
                    IList<string> list = GetLines(loader, file.Trim());
                    foreach (string line in list)
                    {
                        string[] mapping = line.Split("\t", 2);
                        builder.Add(CharBuffer.Wrap(mapping[0]), CharBuffer.Wrap(mapping[1]));
                    }
                }

                dictionary = builder.Build();
            }
        }
    }

    public virtual bool IsIgnoreCase()
    {
        return ignoreCase;
    }

    public override TokenStream Create(TokenStream input)
    {
        return dictionary == null ? input : new StemmerOverrideFilter(input, dictionary);
    }
}