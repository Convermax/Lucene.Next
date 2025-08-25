using Lucene.Analysis;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Processors;
using Lucene.Queryparser.Flexible.Core.Util;
using static Lucene.Queryparser.Flexible.Standard.Config.StandardQueryConfigHandler;
using Lucene.Queryparser.Flexible.Standard.Nodes;
using Lucene.Queryparser.Flexible.Standard.Parser;
using Lucene.Search;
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

namespace Lucene.Queryparser.Flexible.Standard.Processors;
public class WildcardQueryNodeProcessor : QueryNodeProcessorImpl
{
    private static readonly Regex WILDCARD_PATTERN = Pattern.Compile("(\\.)|([?*]+)");
    // because we call utf8ToString, this will only work with the default TermToBytesRefAttribute
    private static string AnalyzeWildcard(Analyzer a, string field, string wildcard)
    {
        // best effort to not pass the wildcard characters through #normalize
        Matcher wildcardMatcher = WILDCARD_PATTERN.Matcher(wildcard);
        StringBuilder sb = new StringBuilder();
        int last = 0;
        while (wildcardMatcher.Find())
        {
            // continue if escaped char
            if (wildcardMatcher.Group(1) != null)
            {
                continue;
            }

            if (wildcardMatcher.Start() > 0)
            {
                string chunk = wildcard.Substring(last, wildcardMatcher.Start());
                BytesRef normalized = a.Normalize(field, chunk);
                sb.Append(normalized.Utf8ToString());
            }

            // append the wildcard character
            sb.Append(wildcardMatcher.Group(2));
            last = wildcardMatcher.End();
        }

        if (last < wildcard.Length())
        {
            string chunk = wildcard.Substring(last);
            BytesRef normalized = a.Normalize(field, chunk);
            sb.Append(normalized.Utf8ToString());
        }

        return sb.ToString();
    }

    public WildcardQueryNodeProcessor()
    {
    }

    protected override QueryNode PostProcessNode(QueryNode node)
    {
        // the old Lucene Parser ignores FuzzyQueryNode that are also PrefixWildcardQueryNode or
        // WildcardQueryNode
        // we do the same here, also ignore empty terms
        if (node is FieldQueryNode || node is FuzzyQueryNode)
        {
            FieldQueryNode fqn = (FieldQueryNode)(node);
            CharSequence text = fqn.GetText();
            // do not process wildcards for TermRangeQueryNode children and
            // QuotedFieldQueryNode to reproduce the old parser behavior
            if (fqn.GetParent() is TermRangeQueryNode || fqn is QuotedFieldQueryNode || text.length() <= 0)
            {
                // Ignore empty terms
                return node;
            }

            if (IsWildcard(text))
            {
                Analyzer analyzer = GetQueryConfigHandler()[ConfigurationKeys.ANALYZER];
                if (analyzer != null)
                {
                    text = AnalyzeWildcard(analyzer, fqn.GetFieldAsString(), text.ToString());
                }

                if (IsPrefixWildcard(text))
                {
                    return new PrefixWildcardQueryNode(fqn.GetField(), text, fqn.GetBegin(), fqn.GetEnd());
                }
                else
                {
                    return new WildcardQueryNode(fqn.GetField(), text, fqn.GetBegin(), fqn.GetEnd());
                }
            }
        }

        return node;
    }

    private bool IsWildcard(CharSequence text)
    {
        if (text == null || text.length() <= 0)
            return false;
        // If a un-escaped '*' or '?' if found return true
        // start at the end since it's more common to put wildcards at the end
        for (int i = text.length() - 1; i >= 0; i--)
        {
            if ((text.CharAt(i) == '*' || text.CharAt(i) == '?') && !UnescapedCharSequence.WasEscaped(text, i))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsPrefixWildcard(CharSequence text)
    {
        if (text == null || text.length() <= 0 || !IsWildcard(text))
            return false;
        // Validate last character is a '*' and was not escaped
        // If single '*' is is a wildcard not prefix to simulate old queryparser
        if (text.CharAt(text.length() - 1) != '*')
            return false;
        if (UnescapedCharSequence.WasEscaped(text, text.length() - 1))
            return false;
        if (text.length() == 1)
            return false;
        // Only make a prefix if there is only one single star at the end and no '?' or '*' characters
        // If single wildcard return false to mimic old queryparser
        for (int i = 0; i < text.length(); i++)
        {
            if (text.CharAt(i) == '?')
                return false;
            if (text.CharAt(i) == '*' && !UnescapedCharSequence.WasEscaped(text, i))
            {
                if (i == text.length() - 1)
                    return true;
                else
                    return false;
            }
        }

        return false;
    }

    protected override QueryNode PreProcessNode(QueryNode node)
    {
        return node;
    }

    protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
    {
        return children;
    }
}