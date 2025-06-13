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

namespace Lucene.Analysis.Ngram;
public class EdgeNGramTokenizer : NGramTokenizer
{
    public static readonly int DEFAULT_MAX_GRAM_SIZE = 1;
    public static readonly int DEFAULT_MIN_GRAM_SIZE = 1;
    /// <summary>
    /// Creates EdgeNGramTokenizer that can generate n-grams in the sizes of the given range
    /// </summary>
    /// <param name = "minGram">the smallest n-gram to generate</param>
    /// <param name = "maxGram">the largest n-gram to generate</param>
    public EdgeNGramTokenizer(int minGram, int maxGram) : base(minGram, maxGram, true)
    {
    }

    /// <summary>
    /// Creates EdgeNGramTokenizer that can generate n-grams in the sizes of the given range
    /// </summary>
    /// <param name = "factory">{@link org.apache.lucene.util.AttributeFactory} to use</param>
    /// <param name = "minGram">the smallest n-gram to generate</param>
    /// <param name = "maxGram">the largest n-gram to generate</param>
    public EdgeNGramTokenizer(AttributeFactory factory, int minGram, int maxGram) : base(factory, minGram, maxGram, true)
    {
    }
}