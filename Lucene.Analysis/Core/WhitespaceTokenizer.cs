using Lucene.Analysis;
using Lucene.Analysis.Util;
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

namespace Lucene.Analysis.Core;
public sealed class WhitespaceTokenizer : CharTokenizer
{
    /// <summary>
    /// Construct a new WhitespaceTokenizer.
    /// </summary>
    public WhitespaceTokenizer()
    {
    }

    /// <summary>
    /// Construct a new WhitespaceTokenizer using a given {@link
    /// org.apache.lucene.util.AttributeFactory}.
    /// </summary>
    /// <param name = "factory">the attribute factory to use for this {@link Tokenizer}</param>
    public WhitespaceTokenizer(AttributeFactory factory) : base(factory)
    {
    }

    /// <summary>
    /// Construct a new WhitespaceTokenizer using a given max token length
    /// </summary>
    /// <param name = "maxTokenLen">maximum token length the tokenizer will emit. Must be greater than 0 and
    ///     less than MAX_TOKEN_LENGTH_LIMIT (1024*1024)</param>
    /// <exception cref = "IllegalArgumentException">if maxTokenLen is invalid.</exception>
    public WhitespaceTokenizer(int maxTokenLen) : base(TokenStream.DEFAULT_TOKEN_ATTRIBUTE_FACTORY, maxTokenLen)
    {
    }

    /// <summary>
    /// Construct a new WhitespaceTokenizer using a given {@link
    /// org.apache.lucene.util.AttributeFactory}.
    /// </summary>
    /// <param name = "factory">the attribute factory to use for this {@link Tokenizer}</param>
    /// <param name = "maxTokenLen">maximum token length the tokenizer will emit. Must be greater than 0 and
    ///     less than MAX_TOKEN_LENGTH_LIMIT (1024*1024)</param>
    /// <exception cref = "IllegalArgumentException">if maxTokenLen is invalid.</exception>
    public WhitespaceTokenizer(AttributeFactory factory, int maxTokenLen) : base(factory, maxTokenLen)
    {
    }

    /// <summary>
    /// Collects only characters which do not satisfy {@link Character#isWhitespace(int)}.
    /// </summary>
    protected override bool IsTokenChar(int c)
    {
        return !Character.IsWhitespace(c);
    }
}