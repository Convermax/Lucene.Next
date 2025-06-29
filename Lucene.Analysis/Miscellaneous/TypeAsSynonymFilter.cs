using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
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
public sealed class TypeAsSynonymFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;
    private readonly TypeAttribute typeAtt;
    private readonly PositionIncrementAttribute posIncrAtt;
    private readonly Lucene.Analysis.Tokenattributes.FlagsAttribute flagsAtt;
    private readonly string prefix;
    private readonly ISet<string> ignore;
    private readonly int synFlagsMask;
    private AttributeSource.State savedToken = null;
    public TypeAsSynonymFilter(TokenStream input) : this(input, null, null, ~0)
    {
    }

    /// <summary>
    /// </summary>
    /// <param name = "input">input tokenstream</param>
    /// <param name = "prefix">Prepend this string to every token type emitted as token text. If null, nothing
    ///     will be prepended.</param>
    public TypeAsSynonymFilter(TokenStream input, string prefix) : this(input, prefix, null, ~0)
    {
    }

    /// <summary>
    /// </summary>
    /// <param name = "input">input tokenstream</param>
    /// <param name = "prefix">Prepend this string to every token type emitted as token text. If null, nothing
    ///     will be prepended.</param>
    /// <param name = "ignore">types to ignore (and not convert to a synonym)</param>
    /// <param name = "synFlagsMask">a mask to control what flags are propagated to the synonym.</param>
    public TypeAsSynonymFilter(TokenStream input, string prefix, ISet<string> ignore, int synFlagsMask) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        typeAtt = AddAttribute<TypeAttribute>(typeof(TypeAttribute));
        posIncrAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        flagsAtt = AddAttribute<Tokenattributes.FlagsAttribute>(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute));
        this.prefix = prefix;
        this.ignore = ignore;
        this.synFlagsMask = synFlagsMask;
    }

    public override bool IncrementToken()
    {
        if (savedToken != null)
        {
            // Emit last token's type at the same position
            RestoreState(savedToken);
            savedToken = null;
            termAtt.SetEmpty();
            if (prefix != null)
            {
                termAtt.Append(prefix);
            }

            termAtt.Append(typeAtt.Type());
            posIncrAtt.SetPositionIncrement(0);
            // control what flags transfer to synonym
            flagsAtt.SetFlags(flagsAtt.GetFlags() & synFlagsMask);
            return true;
        }
        else if (input.IncrementToken())
        {
            // No pending token type to emit
            string type = typeAtt.Type();
            if (ignore == null || !ignore.Contains(type))
            {
                savedToken = CaptureState();
            }

            return true;
        }

        return false;
    }

    public override void Reset()
    {
        base.Reset();
        savedToken = null;
    }
}