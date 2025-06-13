using Lucene.Analysis;
using Lucene.Util;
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

namespace Lucene.Analysis.Pattern;
public class SimplePatternSplitTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "simplePatternSplit";
    public static readonly string PATTERN = "pattern";
    private readonly Lucene.Util.Automaton.Automaton dfa;
    private readonly int determinizeWorkLimit;
    /// <summary>
    /// Creates a new SimpleSplitPatternTokenizerFactory
    /// </summary>
    public SimplePatternSplitTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        determinizeWorkLimit = GetInt(args, "determinizeWorkLimit", Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        dfa = Operations.Determinize(new RegExp(Require(args, PATTERN)).ToAutomaton(), determinizeWorkLimit);
        if (args.IsEmpty() == false)
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SimplePatternSplitTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override SimplePatternSplitTokenizer Create(AttributeFactory factory)
    {
        return new SimplePatternSplitTokenizer(factory, dfa);
    }
}