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

namespace Lucene.Analysis.Payloads;
public class DelimitedPayloadTokenFilterFactory : TokenFilterFactory, ResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "delimitedPayload";
    public static readonly string ENCODER_ATTR = "encoder";
    public static readonly string DELIMITER_ATTR = "delimiter";
    private readonly string encoderClass;
    private readonly char delimiter;
    private PayloadEncoder encoder;
    /// <summary>
    /// Creates a new DelimitedPayloadTokenFilterFactory
    /// </summary>
    public DelimitedPayloadTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        encoderClass = Require(args, ENCODER_ATTR);
        delimiter = GetChar(args, DELIMITER_ATTR, '|');
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public DelimitedPayloadTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override DelimitedPayloadTokenFilter Create(TokenStream input)
    {
        return new DelimitedPayloadTokenFilter(input, delimiter, encoder);
    }

    public virtual void Inform(ResourceLoader loader)
    {
        if (encoderClass.Equals("float"))
        {
            encoder = new FloatEncoder();
        }
        else if (encoderClass.Equals("integer"))
        {
            encoder = new IntegerEncoder();
        }
        else if (encoderClass.Equals("identity"))
        {
            encoder = new IdentityEncoder();
        }
        else
        {
            encoder = loader.NewInstance<PayloadEncoder>(encoderClass, typeof(PayloadEncoder));
        }
    }
}