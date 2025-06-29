using J2N;
using J2N.Collections;
using J2N.IO;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading;
using J2N.Threading.Atomic;
using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Util;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;
using static Lucene.Analysis.Commongrams.CommonGramsFilter;

namespace Lucene.Analysis.Commongrams;
[IgnoreRandomChains(reason: "TODO: doesn't handle graph inputs")]
public sealed class CommonGramsQueryFilter : TokenFilter
{
    private readonly TypeAttribute typeAttribute;
    private readonly PositionIncrementAttribute posIncAttribute;
    private readonly PositionLengthAttribute posLengthAttribute;
    private State previous;
    private string previousType;
    private bool exhausted;
    /// <summary>
    /// Constructs a new CommonGramsQueryFilter based on the provided CommonGramsFilter
    /// </summary>
    /// <param name = "input">CommonGramsFilter the QueryFilter will use</param>
    public CommonGramsQueryFilter(CommonGramsFilter input) : base(input)
    {
        typeAttribute = AddAttribute<TypeAttribute>(typeof(TypeAttribute));
        posIncAttribute = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        posLengthAttribute = AddAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
    }

    public override void Reset()
    {
        base.Reset();
        previous = null;
        previousType = null;
        exhausted = false;
    }

    /// <summary>
    /// Output bigrams whenever possible to optimize queries. Only output unigrams when they are not a
    /// member of a bigram. Example:
    /// 
    /// <ul>
    ///   <li>input: "the rain in spain falls mainly"
    ///   <li>output:"the-rain", "rain-in" ,"in-spain", "falls", "mainly"
    /// </ul>
    /// </summary>
    public override bool IncrementToken()
    {
        while (!exhausted && input.IncrementToken())
        {
            State current = CaptureState();
            if (previous != null && !IsGramType())
            {
                RestoreState(previous);
                previous = current;
                previousType = typeAttribute.Type();
                if (IsGramType())
                {
                    posIncAttribute.SetPositionIncrement(1);
                    // We must set this back to 1 (from e.g. 2 or higher) otherwise the token graph is
                    // disconnected:
                    posLengthAttribute.SetPositionLength(1);
                }

                return true;
            }

            previous = current;
        }

        exhausted = true;
        if (previous == null || GRAM_TYPE.Equals(previousType))
        {
            return false;
        }

        RestoreState(previous);
        previous = null;
        if (IsGramType())
        {
            posIncAttribute.SetPositionIncrement(1);
            // We must set this back to 1 (from e.g. 2 or higher) otherwise the token graph is
            // disconnected:
            posLengthAttribute.SetPositionLength(1);
        }

        return true;
    }

    /// <summary>
    /// Convenience method to check if the current type is a gram type
    /// </summary>
    /// <returns>{@code true} if the current type is a gram type, {@code false} otherwise</returns>
    public bool IsGramType()
    {
        return GRAM_TYPE.Equals(typeAttribute.Type());
    }
}