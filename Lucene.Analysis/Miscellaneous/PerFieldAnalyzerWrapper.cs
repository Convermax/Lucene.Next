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
public sealed class PerFieldAnalyzerWrapper : DelegatingAnalyzerWrapper
{
    private readonly Analyzer defaultAnalyzer;
    private readonly IDictionary<string, Analyzer> fieldAnalyzers;
    /// <summary>
    /// Constructs with default analyzer.
    /// </summary>
    /// <param name = "defaultAnalyzer">Any fields not specifically defined to use a different analyzer will use
    ///     the one provided here.</param>
    public PerFieldAnalyzerWrapper(Analyzer defaultAnalyzer) : this(defaultAnalyzer, null)
    {
    }

    /// <summary>
    /// Constructs with default analyzer and a map of analyzers to use for specific fields.
    /// </summary>
    /// <param name = "defaultAnalyzer">Any fields not specifically defined to use a different analyzer will use
    ///     the one provided here.</param>
    /// <param name = "fieldAnalyzers">a Map (String field name to the Analyzer) to be used for those fields</param>
    public PerFieldAnalyzerWrapper(Analyzer defaultAnalyzer, Dictionary<string, Analyzer> fieldAnalyzers) : base(PER_FIELD_REUSE_STRATEGY)
    {
        this.defaultAnalyzer = defaultAnalyzer;
        this.fieldAnalyzers = (fieldAnalyzers != null) ? fieldAnalyzers : Collections.EmptyMap<string, Analyzer>();
    }

    protected override Analyzer GetWrappedAnalyzer(string fieldName)
    {
        Analyzer? analyzer = fieldAnalyzers.GetValueOrDefaultNullable(fieldName);
        return (analyzer != null) ? analyzer : defaultAnalyzer;
    }

    public override string ToString()
    {
        return "PerFieldAnalyzerWrapper(" + fieldAnalyzers + ", default=" + defaultAnalyzer + ")";
    }
}