using Lucene.Analysis;
using static Lucene.Analysis.Pattern.PatternTypingFilter;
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
using System.Globalization;

namespace Lucene.Analysis.Pattern;
public class PatternTypingFilterFactory : TokenFilterFactory, ResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "patternTyping";
    private readonly string patternFile;
    private PatternTypingRule[] rules;
    /// <summary>
    /// Creates a new PatternTypingFilterFactory
    /// </summary>
    public PatternTypingFilterFactory(Dictionary<string, string> args) : base(args)
    {
        patternFile = Require(args, "patternFile");
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PatternTypingFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(ResourceLoader loader)
    {
        IList<PatternTypingRule> ruleList = new List<PatternTypingRule>();
        IList<string> lines = GetLines(loader, patternFile);
        // format: # regex ::: typename[_$1[_$2 ...]]    (technically _$1 does not need the '_' but it
        // usually makes sense)
        // eg: 2 (\d+\(?([a-z])\)?\(?(\d+)\)? ::: legal3_$1_$2_3
        // which yields legal3_501_c_3 for 501(c)(3) or 501c3 and sets the second lowest bit in flags
        foreach (string curr in lines)
        {
            string line = curr;
            // no leading spaces allowed
            int firstSpace = line.IndexOf(' ');
            int flagsVal = int.Parse(line.Substring(0, firstSpace), CultureInfo.InvariantCulture);
            line = line.Substring(firstSpace + 1);
            string[] split = line.SplitJava(" ::: "); // arbitrary, unlikely to occur in a useful regex easy to read
            if (split.Length != 2)
            {
                throw new Exception("The PatternTypingFilter: Always two there are, no more, no less, a pattern and a replacement (separated by ' ::: ' )");
            }

            Regex compiled = new Regex(split[0], RegexOptions.Compiled);
            ruleList.Add(new PatternTypingRule(compiled, flagsVal, split[1]));
        }

        this.rules = ruleList.ToArray();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new PatternTypingFilter(input, rules);
    }
}