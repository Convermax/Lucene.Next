using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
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
public sealed class DropIfFlaggedFilter : FilteringTokenFilter
{
    private readonly Lucene.Analysis.Tokenattributes.FlagsAttribute flagsAtt;
    private readonly int dropFlags;
    /// <summary>
    /// Construct a token stream filtering the given input.
    /// </summary>
    /// <param name = "input">the source stream</param>
    /// <param name = "dropFlags">a combination of flags that indicates that the token should be dropped.</param>
    public DropIfFlaggedFilter(TokenStream input, int dropFlags) : base(input)
    {
        flagsAtt = AddAttribute<Tokenattributes.FlagsAttribute>(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute));
        this.dropFlags = dropFlags;
    }

    protected override bool Accept()
    {
        return (flagsAtt.GetFlags() & dropFlags) != dropFlags;
    }
}