using Lucene.Analysis;
using Lucene.Analysis.Charfilter;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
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
public class TestPatternTokenizer : BaseTokenStreamTestCase
{
    public virtual void TestSplitting()
    {
        // get stuff between "'"
        string qpattern = "\\'([^\\']+)\\'";
        string[][] tests = new[]
        {
            new[]
            {
                "-1",
                "--",
                "aaa--bbb--ccc",
                "aaa bbb ccc"
            },
            new[]
            {
                "-1",
                ":",
                "aaa:bbb:ccc",
                "aaa bbb ccc"
            },
            new[]
            {
                "-1",
                "[ \\t\\n\\x0B\\f\\r]",
                "aaa   bbb \t\tccc  ",
                "aaa bbb ccc"
            },
            new[]
            {
                "-1",
                ":",
                "boo:and:foo",
                "boo and foo"
            },
            new[]
            {
                "-1",
                "o",
                "boo:and:foo",
                "b :and:f"
            },
            new[]
            {
                "0",
                ":",
                "boo:and:foo",
                ": :"
            },
            new[]
            {
                "0",
                qpattern,
                "aaa 'bbb' 'ccc'",
                "'bbb' 'ccc'"
            },
            new[]
            {
                "1",
                qpattern,
                "aaa 'bbb' 'ccc'",
                "bbb ccc"
            }
        };
        foreach (string[] test in tests)
        {
            Tokenizer stream = new PatternTokenizer(NewAttributeFactory(), new Regex(test[1], RegexOptions.Compiled), int.Parse(test[0]));
            stream.SetReader(new System.IO.StringReader(test[2]));
            string @out = TsToString(stream);
            AssertEquals("pattern: " + test[1] + " with input: " + test[2], test[3], @out); // Make sure it is the same as if we called 'split'
        // test disabled, as we remove empty tokens
        /*if( "-1".equals( test[0] ) ) {
        String[] split = test[2].split( test[1] );
        stream = tokenizer.create( new StringReader( test[2] ) );
        int i=0;
        for( Token t = stream.next(); null != t; t = stream.next() )
        {
          assertEquals( "split: "+test[1] + " "+i, split[i++], new String(t.termBuffer(), 0, t.termLength()) );
        }
      }*/
        }
    }

    public virtual void TestOffsetCorrection()
    {
        string INPUT = "G&uuml;nther G&uuml;nther is here";
        // create MappingCharFilter
        NormalizeCharMap.Builder builder = new NormalizeCharMap.Builder();
        builder.Add("&uuml;", "ü");
        NormalizeCharMap normMap = builder.Build();
        CharFilter charStream = new MappingCharFilter(normMap, new System.IO.StringReader(INPUT));
        // create PatternTokenizer
        Tokenizer stream = new PatternTokenizer(NewAttributeFactory(), new Regex("[,;/\\s]+", RegexOptions.Compiled), -1);
        stream.SetReader(charStream);
        AssertTokenStreamContents(stream, new string[] { "Günther", "Günther", "is", "here" }, new int[] { 0, 13, 26, 29 }, new int[] { 12, 25, 28, 33 }, INPUT.Length);
        charStream = new MappingCharFilter(normMap, new System.IO.StringReader(INPUT));
        stream = new PatternTokenizer(NewAttributeFactory(), new Regex("Günther", RegexOptions.Compiled), 0);
        stream.SetReader(charStream);
        AssertTokenStreamContents(stream, new string[] { "Günther", "Günther" }, new int[] { 0, 13 }, new int[] { 12, 25 }, INPUT.Length);
    }

    /// <summary>
    /// TODO: rewrite tests not to use string comparison.
    /// </summary>
    private static string TsToString(TokenStream @in)
    {
        StringBuilder @out = new StringBuilder();
        CharTermAttribute termAtt = @in.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        // extra safety to enforce, that the state is not preserved and also
        // assign bogus values
        @in.ClearAttributes();
        termAtt.SetEmpty().Append("bogusTerm");
        @in.Reset();
        while (@in.IncrementToken())
        {
            if (@out.Length > 0)
                @out.Append(' ');
            @out.Append(termAtt);
            @in.ClearAttributes();
            termAtt.SetEmpty().Append("bogusTerm");
        }

        @in.Dispose();
        return @out.ToString();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer a = new AnonymousAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
        Analyzer b = new AnonymousAnalyzer1();
        CheckRandomData(Random(), b, 200 * RANDOM_MULTIPLIER);
        b.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new PatternTokenizer(NewAttributeFactory(), new Regex("a", RegexOptions.Compiled), -1);
            return new TokenStreamComponents(tokenizer);
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new PatternTokenizer(NewAttributeFactory(), new Regex("a", RegexOptions.Compiled), 0);
            return new TokenStreamComponents(tokenizer);
        }
    }

    // LUCENE-6814
    [Nightly]
    public virtual void TestHeapFreedAfterClose()
    {
        // TODO: can we move this to BaseTSTC to catch other "hangs onto heap"ers?
        // Build a 1MB string:
        StringBuilder b = new StringBuilder(1024 * 1024);
        for (int i = 0; i < 1024; i++)
        {
            // 1023 spaces, then an x
            for (int j = 0; j < 1023; j++)
            {
                b.Append(' ');
            }

            b.Append('x');
        }

        string big = b.ToString();
        Regex x = new Regex("x", RegexOptions.Compiled);
        IList<Tokenizer> tokenizers = new List<Tokenizer>();
        for (int i = 0; i < 512; i++)
        {
            Tokenizer stream = new PatternTokenizer(x, -1);
            tokenizers.Add(stream);
            stream.SetReader(new System.IO.StringReader(big));
            stream.Reset();
            for (int j = 0; j < 1024; j++)
            {
                AssertTrue(stream.IncrementToken());
            }

            AssertFalse(stream.IncrementToken());
            stream.End();
            stream.Dispose();
        }
    }
}