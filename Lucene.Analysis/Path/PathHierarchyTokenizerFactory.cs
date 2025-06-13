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

namespace Lucene.Analysis.Path;
public class PathHierarchyTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "pathHierarchy";
    private readonly char delimiter;
    private readonly char replacement;
    private readonly bool reverse;
    private readonly int skip;
    /// <summary>
    /// Creates a new PathHierarchyTokenizerFactory
    /// </summary>
    public PathHierarchyTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        delimiter = GetChar(args, "delimiter", PathHierarchyTokenizer.DEFAULT_DELIMITER);
        replacement = GetChar(args, "replace", delimiter);
        reverse = GetBoolean(args, "reverse", false);
        skip = GetInt(args, "skip", PathHierarchyTokenizer.DEFAULT_SKIP);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PathHierarchyTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override Tokenizer Create(AttributeFactory factory)
    {
        if (reverse)
        {
            return new ReversePathHierarchyTokenizer(factory, delimiter, replacement, skip);
        }

        return new PathHierarchyTokenizer(factory, delimiter, replacement, skip);
    }
}