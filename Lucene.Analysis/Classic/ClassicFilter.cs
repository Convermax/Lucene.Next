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

namespace Lucene.Analysis.Classic;
public class ClassicFilter : TokenFilter
{
    /// <summary>
    /// Construct filtering <i>in</i>.
    /// </summary>
    public ClassicFilter(TokenStream @in) : base(@in)
    {
        typeAtt = AddAttribute<TypeAttribute>(typeof(TypeAttribute));
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    private static readonly string APOSTROPHE_TYPE = ClassicTokenizer.TOKEN_TYPES[ClassicTokenizer.APOSTROPHE];
    private static readonly string ACRONYM_TYPE = ClassicTokenizer.TOKEN_TYPES[ClassicTokenizer.ACRONYM];
    // this filters uses attribute type
    private readonly TypeAttribute typeAtt;
    private readonly CharTermAttribute termAtt;
    /// <summary>
    /// Returns the next token in the stream, or null at EOS.
    /// 
    /// <p>Removes <code>'s</code> from the end of words.
    /// 
    /// <p>Removes dots from acronyms.
    /// </summary>
    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
        {
            return false;
        }

        char[] buffer = termAtt.Buffer();
        int bufferLength = termAtt.Length;
        string type = typeAtt.Type();
        // remove 's
        if (type == APOSTROPHE_TYPE && bufferLength >= 2 && buffer[bufferLength - 2] == '\'' && (buffer[bufferLength - 1] == 's' || buffer[bufferLength - 1] == 'S'))
        {
            // Strip last 2 characters off
            termAtt.SetLength(bufferLength - 2);
        }
        else if (type == ACRONYM_TYPE)
        {
            // remove dots
            int upto = 0;
            for (int i = 0; i < bufferLength; i++)
            {
                char c = buffer[i];
                if (c != '.')
                    buffer[upto++] = c;
            }

            termAtt.SetLength(upto);
        }

        return true;
    }
}