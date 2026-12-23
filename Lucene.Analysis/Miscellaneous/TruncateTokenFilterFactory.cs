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

namespace Lucene.Analysis.Miscellaneous;
public class TruncateTokenFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "truncate";
    public static readonly string TRUNCATE_AFTER_CODEPOINTS_KEY = "truncateAfterCodePoints";
    public static readonly string TRUNCATE_AFTER_CHARS_KEY = "truncateAfterChars";
    private readonly int truncateAfter;
    private readonly Func<TokenStream, int, TruncateTokenFilter> factory;
    public TruncateTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        Dictionary<string, Func<TokenStream, int, TruncateTokenFilter>> paramMapping = new Dictionary<string, Func<TokenStream, int, TruncateTokenFilter>>
        {
            { TRUNCATE_AFTER_CODEPOINTS_KEY, TruncateTokenFilter.TruncateAfterCodePoints },
            { TRUNCATE_AFTER_CHARS_KEY, TruncateTokenFilter.TruncateAfterChars }
        };
        var avail = paramMapping.Keys.Where(args.ContainsKey).ToList();
        if (avail.Count() > 1)
        {
            throw new ArgumentException("Can only give one of the following parameters: [" + string.Join(", ", paramMapping.Keys) + "]");
        }

        string truncationMode = luceneMatchVersion.OnOrAfter(Lucene.Util.Version.LUCENE_10_5_0)
            ? TRUNCATE_AFTER_CODEPOINTS_KEY
            : TRUNCATE_AFTER_CHARS_KEY;
        string param = avail.FirstOrDefault() ?? truncationMode;
        this.truncateAfter = GetInt(args, param, 5);
        this.factory = paramMapping[param];
        if (truncateAfter < 1)
        {
            throw new ArgumentException(param + " parameter must be a positive number: " + truncateAfter);
        }

        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameter(s): " + args.MapToString());
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public TruncateTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return factory(input, truncateAfter);
    }
}
