using Lucene.Analysis;
using Lucene.Util.Automaton;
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
public class ConcatenateGraphFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "concatenateGraph";
    private Character tokenSeparator;
    private bool preservePositionIncrements;
    private int maxGraphExpansions;
    public ConcatenateGraphFilterFactory(Dictionary<string, string> args) : base(args)
    {
        tokenSeparator = GetCharacter(args, "tokenSeparator", ConcatenateGraphFilter.DEFAULT_TOKEN_SEPARATOR);
        preservePositionIncrements = GetBoolean(args, "preservePositionIncrements", ConcatenateGraphFilter.DEFAULT_PRESERVE_POSITION_INCREMENTS);
        maxGraphExpansions = GetInt(args, "maxGraphExpansions", ConcatenateGraphFilter.DEFAULT_MAX_GRAPH_EXPANSIONS);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ConcatenateGraphFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new ConcatenateGraphFilter(input, tokenSeparator, preservePositionIncrements, maxGraphExpansions);
    }

    protected virtual Character GetCharacter(Dictionary<string, string> args, string name, Character defaultVal)
    {
        string s = args.Remove(name);
        if (s == null)
        {
            return defaultVal;
        }
        else if (s.Length() == 0)
        {
            return null;
        }
        else
        {
            if (s.Length() != 1)
            {
                throw new ArgumentException(name + " should be a char. \"" + s + "\" is invalid");
            }
            else
            {
                return s.CharAt(0);
            }
        }
    }
}