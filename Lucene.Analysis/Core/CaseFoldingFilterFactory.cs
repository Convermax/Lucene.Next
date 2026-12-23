using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Analysis.Util;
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
/// <summary>
/// Factory for {@link CaseFoldingFilter}.
///
/// <pre><code class="language-xml">
/// &lt;fieldType name="text_fold" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.CaseFoldingFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;</code></pre>
/// </summary>
/// <remarks>@since 10.6.0</remarks>
/// <remarks>@lucene.spi {@value #NAME}</remarks>
public class CaseFoldingFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "caseFolding";

    /// <summary>
    /// Creates a new CaseFoldingFilterFactory
    /// </summary>
    public CaseFoldingFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args.MapToString());
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CaseFoldingFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new CaseFoldingFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
