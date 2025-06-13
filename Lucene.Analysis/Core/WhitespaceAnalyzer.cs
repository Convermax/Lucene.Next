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

namespace Lucene.Analysis.Core;
public sealed class WhitespaceAnalyzer : Analyzer
{
    private readonly int maxTokenLength;
    /// <summary>
    /// Creates a new {@link WhitespaceAnalyzer} with a maximum token length of 255 chars
    /// </summary>
    public WhitespaceAnalyzer() : this(WhitespaceTokenizer.DEFAULT_MAX_WORD_LEN)
    {
    }

    /// <summary>
    /// Creates a new {@link WhitespaceAnalyzer} with a custom maximum token length
    /// </summary>
    /// <param name = "maxTokenLength">the maximum token length the analyzer will emit</param>
    public WhitespaceAnalyzer(int maxTokenLength)
    {
        this.maxTokenLength = maxTokenLength;
    }

    protected override TokenStreamComponents CreateComponents(string fieldName)
    {
        return new TokenStreamComponents(new WhitespaceTokenizer(maxTokenLength));
    }
}