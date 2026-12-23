using Lucene.Util;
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
using System.Runtime.InteropServices;
using System.Globalization;

namespace Lucene.Analysis;
/// <summary>
/// Normalizes token text by applying Unicode simple case folding.
/// </summary>
/// <remarks>@see <a href="https://www.unicode.org/Public/latest/ucd/CaseFolding.txt">Unicode Case Folding
/// mappings</a></remarks>
/// <remarks>@since 10.6.0</remarks>
public class CaseFoldingFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;

    /// <summary>
    /// Create a new CaseFoldingFilter.
    /// </summary>
    /// <param name = "in">TokenStream to filter</param>
    public CaseFoldingFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public sealed override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            CharacterUtils.SimpleCaseFold(termAtt.Buffer, 0, termAtt.Length);
            return true;
        }
        else
        {
            return false;
        }
    }
}
