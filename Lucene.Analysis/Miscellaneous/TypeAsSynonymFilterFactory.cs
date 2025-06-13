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
public class TypeAsSynonymFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "typeAsSynonym";
    private readonly string prefix;
    private readonly HashSet<string> ignore;
    private readonly int synFlagMask;
    public TypeAsSynonymFilterFactory(Dictionary<string, string> args) : base(args)
    {
        // default value is null
        prefix = Get(args, "prefix");
        ignore = GetSet(args, "ignore");
        synFlagMask = GetInt(args, "synFlagsMask", ~0);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public TypeAsSynonymFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new TypeAsSynonymFilter(input, prefix, ignore, synFlagMask);
    }
}