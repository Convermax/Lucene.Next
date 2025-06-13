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

namespace Lucene.Analysis.Payloads;
public class NumericPayloadTokenFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "numericPayload";
    private readonly float payload;
    private readonly string typeMatch;
    /// <summary>
    /// Creates a new NumericPayloadTokenFilterFactory
    /// </summary>
    public NumericPayloadTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        payload = RequireFloat(args, "payload");
        typeMatch = Require(args, "typeMatch");
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public NumericPayloadTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override NumericPayloadTokenFilter Create(TokenStream input)
    {
        return new NumericPayloadTokenFilter(input, payload, typeMatch);
    }
}