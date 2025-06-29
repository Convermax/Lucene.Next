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

namespace Lucene.Analysis.Util;
public sealed class ElisionFilter : TokenFilter
{
    private readonly CharArraySet articles;
    private readonly CharTermAttribute termAtt;
    /// <summary>
    /// Constructs an elision filter with a Set of stop words
    /// </summary>
    /// <param name = "input">the source {@link TokenStream}</param>
    /// <param name = "articles">a set of stopword articles</param>
    public ElisionFilter(TokenStream input, CharArraySet articles) : base(input)
    {
        this.articles = Objects.RequireNonNull(articles, "articles");
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    /// <summary>
    /// Increments the {@link TokenStream} with a {@link CharTermAttribute} without elisioned start
    /// </summary>
    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            char[] termBuffer = termAtt.Buffer();
            int termLength = termAtt.Length;
            int index = -1;
            for (int i = 0; i < termLength; i++)
            {
                char ch = termBuffer[i];
                if (ch == '\'' || ch == '’')
                {
                    index = i;
                    break;
                }
            }

            // An apostrophe has been found. If the prefix is an article strip it off.
            if (index >= 0 && articles.Contains(termBuffer, 0, index))
            {
                termAtt.CopyBuffer(termBuffer, index + 1, termLength - (index + 1));
            }

            return true;
        }
        else
        {
            return false;
        }
    }
}