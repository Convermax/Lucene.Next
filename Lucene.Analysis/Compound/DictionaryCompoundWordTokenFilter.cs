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

namespace Lucene.Analysis.Compound;
public class DictionaryCompoundWordTokenFilter : CompoundWordTokenFilterBase
{
    private bool onlyLongestMatchNoSubwords = false;
    /// <summary>
    /// Creates a new {@link DictionaryCompoundWordTokenFilter}
    /// </summary>
    /// <param name = "input">the {@link org.apache.lucene.analysis.TokenStream} to process</param>
    /// <param name = "dictionary">the word dictionary to match against.</param>
    public DictionaryCompoundWordTokenFilter(TokenStream input, CharArraySet dictionary) : base(input, dictionary)
    {
        if (dictionary == null)
        {
            throw new ArgumentException("dictionary must not be null");
        }
    }

    /// <summary>
    /// Creates a new {@link DictionaryCompoundWordTokenFilter}
    /// </summary>
    /// <param name = "input">the {@link org.apache.lucene.analysis.TokenStream} to process</param>
    /// <param name = "dictionary">the word dictionary to match against.</param>
    /// <param name = "minWordSize">only words longer than this get processed</param>
    /// <param name = "minSubwordSize">only subwords longer than this get to the output stream</param>
    /// <param name = "maxSubwordSize">only subwords shorter than this get to the output stream</param>
    /// <param name = "onlyLongestMatchIgnoreSubwords">Subwords are ignored, e.g. if a word contains 'schwein',
    ///     only the longer word 'schwein' will be extracted, the subword 'wein' will be ignored.
    ///     Supersede parameter onlyLongestMatch</param>
    public DictionaryCompoundWordTokenFilter(TokenStream input, CharArraySet dictionary, int minWordSize, int minSubwordSize, int maxSubwordSize, bool onlyLongestMatchIgnoreSubwords) : base(input, dictionary, minWordSize, minSubwordSize, maxSubwordSize, false)
    {
        this.onlyLongestMatchNoSubwords = onlyLongestMatchIgnoreSubwords;
        if (dictionary == null)
        {
            throw new ArgumentException("dictionary must not be null");
        }
    }

    protected override void Decompose()
    {
        bool onlyLongestMatch = this.onlyLongestMatch || onlyLongestMatchNoSubwords;
        int len = termAtt.Length;
        for (int i = 0; i <= len - this.minSubwordSize; ++i)
        {
            CompoundToken longestMatchToken = null;
            for (int j = this.minSubwordSize; j <= this.maxSubwordSize; ++j)
            {
                if (i + j > len)
                {
                    break;
                }

                if (dictionary.Contains(termAtt.Buffer, i, j))
                {
                    if (onlyLongestMatch)
                    {
                        if (longestMatchToken != null)
                        {
                            if (longestMatchToken.txt.Length < j)
                            {
                                longestMatchToken = new CompoundToken(this, i, j);
                            }
                        }
                        else
                        {
                            longestMatchToken = new CompoundToken(this, i, j);
                        }
                    }
                    else
                    {
                        tokens.Add(new CompoundToken(this, i, j));
                    }
                }
            }

            if (longestMatchToken != null)
            {
                tokens.Add(longestMatchToken);
                if (onlyLongestMatchNoSubwords)
                {
                    i += longestMatchToken.txt.Length - 1;
                }
            }
        }
    }
}