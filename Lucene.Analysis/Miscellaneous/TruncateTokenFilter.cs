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
public sealed class TruncateTokenFilter : TokenFilter
{
    private readonly CharTermAttribute termAttribute;
    private readonly KeywordAttribute keywordAttr;
    private readonly int truncateAfter;
    private readonly bool useCodePoints;
    /// <summary>
    /// Returns a filter with a prefix of {@code nCodePoints}.
    /// </summary>
    public static TruncateTokenFilter TruncateAfterCodePoints(TokenStream input, int nCodePoints)
    {
        return new TruncateTokenFilter(input, nCodePoints, true);
    }

    /// <summary>
    /// Returns a filter with a prefix of {@code nChars} Java Characters. This may split surrogate
    /// pairs.
    /// </summary>
    public static TruncateTokenFilter TruncateAfterChars(TokenStream input, int nChars)
    {
        return new TruncateTokenFilter(input, nChars, false);
    }

    /// <summary>
    /// Instantiates filter with a prefix of {@code nChars} Java Characters. This may split surrogate
    /// pairs.
    /// </summary>
    /// <remarks>
    /// @deprecatedThis constructor is deprecated, use {@link #truncateAfterChars(TokenStream, int)}
    ///     for backwards compatibility, or {@link #truncateAfterCodePoints(TokenStream, int)} to be
    ///     unicode conformant.
    /// </remarks>
    public TruncateTokenFilter(TokenStream input, int nChars) : this(input, nChars, false)
    {
    }

    private TruncateTokenFilter(TokenStream input, int truncateAfter, bool useCodePoints) : base(input)
    {
        termAttribute = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAttr = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
        if (truncateAfter < 1)
        {
            throw new ArgumentException("truncateAfter parameter must be a positive number: " + truncateAfter);
        }

        this.truncateAfter = truncateAfter;
        this.useCodePoints = useCodePoints;
    }

    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
        {
            return false;
        }

        if (keywordAttr.IsKeyword())
        {
            return true;
        }

        int len = termAttribute.Length;
        if (len <= truncateAfter)
        {
            // the term is short enough, so we do not need to modify it
            // (works for both chars and codepoints)
            return true;
        }

        if (useCodePoints)
        {
            // code based on ICU4J's com.ibm.icu.text.UTF16#findOffsetFromCodePoint(...) implementation:
            char[] arr = termAttribute.Buffer;
            int ofs = 0, remaining = truncateAfter;
            while (ofs < len && remaining > 0)
            {
                if (char.IsHighSurrogate(arr[ofs++]) && ofs < len && char.IsLowSurrogate(arr[ofs]))
                {
                    ofs++;
                }

                remaining--;
            }

            // check if we actually reached the limit and set new length based on calculated offset:
            if (remaining == 0)
            {
                termAttribute.SetLength(ofs);
            }
        }
        else
        {
            termAttribute.SetLength(truncateAfter);
        }

        return true;
    }
}