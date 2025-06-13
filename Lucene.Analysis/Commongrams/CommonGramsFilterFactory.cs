using Lucene.Analysis;
using Lucene.Analysis.En;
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

namespace Lucene.Analysis.Commongrams;
public class CommonGramsFilterFactory : AbstractWordsFileFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "commonGrams";
    /// <summary>
    /// Creates a new CommonGramsFilterFactory
    /// </summary>
    public CommonGramsFilterFactory(Dictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CommonGramsFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual CharArraySet GetCommonWords()
    {
        return GetWords();
    }

    protected override CharArraySet CreateDefaultWords()
    {
        return new CharArraySet(EnglishAnalyzer.ENGLISH_STOP_WORDS_SET, IsIgnoreCase());
    }

    public override TokenFilter Create(TokenStream input)
    {
        CommonGramsFilter commonGrams = new CommonGramsFilter(input, GetWords());
        return commonGrams;
    }
}