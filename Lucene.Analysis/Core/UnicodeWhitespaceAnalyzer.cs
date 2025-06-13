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
public sealed class UnicodeWhitespaceAnalyzer : Analyzer
{
    /// <summary>
    /// Creates a new {@link UnicodeWhitespaceAnalyzer}
    /// </summary>
    public UnicodeWhitespaceAnalyzer()
    {
    }

    protected override TokenStreamComponents CreateComponents(string fieldName)
    {
        return new TokenStreamComponents(new UnicodeWhitespaceTokenizer());
    }
}