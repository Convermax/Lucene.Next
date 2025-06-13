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

namespace Lucene.Analysis.Commongrams;
public class CommonGramsQueryFilterFactory : CommonGramsFilterFactory
{
    public static readonly string NAME = "commonGramsQuery";
    /// <summary>
    /// Creates a new CommonGramsQueryFilterFactory
    /// </summary>
    public CommonGramsQueryFilterFactory(Dictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CommonGramsQueryFilterFactory()
    {
        throw DefaultCtorException();
    }

    /// <summary>
    /// Create a CommonGramsFilter and wrap it with a CommonGramsQueryFilter
    /// </summary>
    public override TokenFilter Create(TokenStream input)
    {
        CommonGramsFilter commonGrams = (CommonGramsFilter)(base.Create(input));
        return new CommonGramsQueryFilter(commonGrams);
    }
}