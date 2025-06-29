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

namespace Lucene.Analysis.Pattern;
public class PatternTypingFilter : TokenFilter
{
    private readonly PatternTypingRule[] replacementAndFlagByPattern;
    private readonly CharTermAttribute termAtt;
    private readonly Lucene.Analysis.Tokenattributes.FlagsAttribute flagAtt;
    private readonly TypeAttribute typeAtt;
    public PatternTypingFilter(TokenStream input, params PatternTypingRule[] replacementAndFlagByPattern) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        flagAtt = AddAttribute<Tokenattributes.FlagsAttribute>(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute));
        typeAtt = AddAttribute<TypeAttribute>(typeof(TypeAttribute));
        if (replacementAndFlagByPattern == null || Stream< PatternTypingRule>.Of(replacementAndFlagByPattern).AnyMatch(Objects.IsNull()))
        {
            throw new NullReferenceException("replacementAndFlagByPattern");
        }

        this.replacementAndFlagByPattern = replacementAndFlagByPattern;
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            foreach (PatternTypingRule rule in replacementAndFlagByPattern)
            {
                Matcher matcher = rule.pattern.Matcher(termAtt);
                if (matcher.Find())
                {
                    // allow 2nd reset() and find() that occurs inside replaceFirst to avoid excess string
                    // creation
                    typeAtt.SetType(matcher.ReplaceFirst(rule.typeTemplate));
                    flagAtt.SetFlags(rule.flags);
                    return true;
                }
            }

            return true;
        }

        return false;
    }

    /// <summary>
    /// Value holding class for pattern typing rules.
    /// </summary>
    public record PatternTypingRule(Regex pattern, int flags, string typeTemplate)
    {
    }
}