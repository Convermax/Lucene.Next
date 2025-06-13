using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
// javadoc @link
using Lucene.Analysis.Tr;
using Org.Tartarus.Snowball;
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

namespace Lucene.Analysis.Snowball;
public sealed class SnowballFilter : TokenFilter
{
    private readonly SnowballStemmer stemmer;
    private readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
    private readonly KeywordAttribute keywordAttr = AddAttribute(typeof(KeywordAttribute));
    public SnowballFilter(TokenStream input, SnowballStemmer stemmer) : base(input)
    {
        this.stemmer = Objects.RequireNonNull(stemmer, "stemmer");
    }

    /// <summary>
    /// Construct the named stemming filter.
    /// 
    /// <p>Available stemmers are listed in {@link org.tartarus.snowball.ext}. The name of a stemmer is
    /// the part of the class name before "Stemmer", e.g., the stemmer in {@link
    /// org.tartarus.snowball.ext.EnglishStemmer} is named "English".
    /// </summary>
    /// <param name = "in">the input tokens to stem</param>
    /// <param name = "name">the name of a stemmer</param>
    public SnowballFilter(TokenStream @in, string name) : base(@in)
    {
        Objects.RequireNonNull(name, "name");
        // it was called "German2" for eons, but snowball folded it into "German" and deleted "German2"
        // for now, don't annoy our users...
        if (name.Equals("German2"))
        {
            name = "German";
        }

        // Class.forName is frowned upon in place of the ResourceLoader but in this case,
        // the factory will use the other constructor so that the program is already loaded.
        try
        {
            Type stemClass = Class.ForName("org.tartarus.snowball.ext." + name + "Stemmer").AsSubclass(typeof(SnowballStemmer));
            stemmer = stemClass.GetConstructor().NewInstance();
        }
        catch (ReflectiveOperationException e)
        {
            throw new ArgumentException("Invalid stemmer class specified: " + name, e);
        }
    }

    /// <summary>
    /// Returns the next input Token, after being stemmed
    /// </summary>
    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (!keywordAttr.IsKeyword())
            {
                char[] termBuffer = termAtt.Buffer();
                int length = termAtt.length();
                stemmer.SetCurrent(termBuffer, length);
                stemmer.Stem();
                char[] finalTerm = stemmer.GetCurrentBuffer();
                int newLength = stemmer.GetCurrentBufferLength();
                if (finalTerm != termBuffer)
                    termAtt.CopyBuffer(finalTerm, 0, newLength);
                else
                    termAtt.SetLength(newLength);
            }

            return true;
        }
        else
        {
            return false;
        }
    }
}