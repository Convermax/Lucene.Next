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

namespace Lucene.Analysis.Miscellaneous;
public class KeepWordFilterFactory : AbstractWordsFileFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "keepWord";
    /// <summary>
    /// Creates a new KeepWordFilterFactory
    /// </summary>
    public KeepWordFilterFactory(Dictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public KeepWordFilterFactory()
    {
        throw DefaultCtorException();
    }

    protected override CharArraySet CreateDefaultWords()
    {
        return null;
    }

    public override TokenStream Create(TokenStream input)
    {
        // if the set is null, it means it was empty
        if (GetWords() == null)
        {
            return input;
        }
        else
        {
            TokenStream filter = new KeepWordFilter(input, GetWords());
            return filter;
        }
    }
}