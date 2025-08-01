using J2N;
using J2N.Collections;
using J2N.IO;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading;
using J2N.Threading.Atomic;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Util;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;
using static Lucene.Document.Field;

namespace Lucene.Misc;
public class TestSweetSpotSimilarity : LuceneTestCase
{
    private static float ComputeNorm(Similarity sim, string field, int length)
    {
        string value = IntStream.Range(0, length).MapToObj(((_) => "a")).Collect(Collectors.Joining(" "));
        Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetSimilarity(sim));
        w.AddDocument(Collections.Singleton(NewTextField(field, value, Field.Store.NO)));
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher searcher = new IndexSearcher(reader);
        searcher.SetSimilarity(sim);
        Explanation expl = searcher.Explain(new TermQuery(new Term(field, "a")), 0);
        reader.Dispose();
        dir.Dispose();
        Explanation norm = FindExplanation(expl, "fieldNorm");
        AssertNotNull(norm);
        return norm.GetValue().FloatValue();
    }

    private static Explanation FindExplanation(Explanation expl, string text)
    {
        if (expl.GetDescription().StartsWith(text))
        {
            return expl;
        }
        else
        {
            foreach (Explanation sub in expl.GetDetails())
            {
                Explanation match = FindExplanation(sub, text);
                if (match != null)
                {
                    return match;
                }
            }
        }

        return null;
    }

    // TODO: rewrite this test to not make thosuands of indexes.
    [Nightly]
    public virtual void TestSweetSpotComputeNorm()
    {
        SweetSpotSimilarity ss = new SweetSpotSimilarity();
        ss.SetLengthNormFactors(1, 1, 0.5F);
        Similarity d = new ClassicSimilarity();
        Similarity s = ss;
        // base case, should degrade
        for (int i = 1; i < 1000; i++)
        {
            AssertEquals("base case: i=" + i, ComputeNorm(d, "bogus", i), ComputeNorm(s, "bogus", i), 0.0F);
        }

        ss.SetLengthNormFactors(3, 10, 0.5F);
        for (int i = 3; i <= 10; i++)
        {
            AssertEquals("3,10: spot i=" + i, 1.0F, ComputeNorm(ss, "bogus", i), 0.0F);
        }

        for (int i = 10; i < 1000; i++)
        {
            float normD = ComputeNorm(d, "bogus", i - 9);
            float normS = ComputeNorm(s, "bogus", i);
            AssertEquals("3,10: 10<x : i=" + i, normD, normS, 0.01F);
        }

        SweetSpotSimilarity ssBar = new SweetSpotSimilarity(false);
        ssBar.SetLengthNormFactors(8, 13, 0.5F);
        SweetSpotSimilarity ssYak = new SweetSpotSimilarity(false);
        ssYak.SetLengthNormFactors(6, 9, 0.5F);
        SweetSpotSimilarity ssA = new SweetSpotSimilarity(false);
        ssA.SetLengthNormFactors(5, 8, 0.5F);
        SweetSpotSimilarity ssB = new SweetSpotSimilarity(false);
        ssB.SetLengthNormFactors(5, 8, 0.1F);
        Similarity sp = new AnonymousPerFieldSimilarityWrapper(ssBar, ssYak, ssA, ssB, ss);
        for (int i = 3; i <= 10; i++)
        {
            AssertEquals("f: 3,10: spot i=" + i, 1.0F, ComputeNorm(sp, "foo", i), 0.0F);
        }

        for (int i = 10; i < 1000; i++)
        {
            float normD = ComputeNorm(d, "foo", i - 9);
            float normS = ComputeNorm(sp, "foo", i);
            AssertEquals("f: 3,10: 10<x : i=" + i, normD, normS, 0.01F);
        }

        for (int i = 8; i <= 13; i++)
        {
            AssertEquals("f: 8,13: spot i=" + i, 1.0F, ComputeNorm(sp, "bar", i), 0.01F);
        }

        for (int i = 6; i <= 9; i++)
        {
            AssertEquals("f: 6,9: spot i=" + i, 1.0F, ComputeNorm(sp, "yak", i), 0.01F);
        }

        for (int i = 13; i < 1000; i++)
        {
            float normD = ComputeNorm(d, "bar", i - 12);
            float normS = ComputeNorm(sp, "bar", i);
            AssertEquals("f: 8,13: 13<x : i=" + i, normD, normS, 0.01F);
        }

        for (int i = 9; i < 1000; i++)
        {
            float normD = ComputeNorm(d, "yak", i - 8);
            float normS = ComputeNorm(sp, "yak", i);
            AssertEquals("f: 6,9: 9<x : i=" + i, normD, normS, 0.01F);
        }

        for (int i = 9; i < 1000; i++)
        {
            float normSS = ComputeNorm(sp, "a", i);
            float normS = ComputeNorm(sp, "b", i);
            AssertTrue("s: i=" + i + " : a=" + normSS + " < b=" + normS, normSS < normS);
        }
    }

    private sealed class AnonymousPerFieldSimilarityWrapper : PerFieldSimilarityWrapper
    {
        public override Similarity Get(string field)
        {
            if (field.Equals("bar"))
                return ssBar;
            else if (field.Equals("yak"))
                return ssYak;
            else if (field.Equals("a"))
                return ssA;
            else if (field.Equals("b"))
                return ssB;
            else
                return ss;
        }

        private readonly SweetSpotSimilarity ssBar;
        private readonly SweetSpotSimilarity ssYak;
        private readonly SweetSpotSimilarity ssA;
        private readonly SweetSpotSimilarity ssB;
        private readonly SweetSpotSimilarity ss;
        public AnonymousPerFieldSimilarityWrapper(SweetSpotSimilarity ssBar, SweetSpotSimilarity ssYak, SweetSpotSimilarity ssA, SweetSpotSimilarity ssB, SweetSpotSimilarity ss)
        {
            this.ssBar = ssBar;
            this.ssYak = ssYak;
            this.ssA = ssA;
            this.ssB = ssB;
            this.ss = ss;
        }
    }

    public virtual void TestSweetSpotTf()
    {
        SweetSpotSimilarity ss = new SweetSpotSimilarity();
        TFIDFSimilarity d = new ClassicSimilarity();
        TFIDFSimilarity s = ss;
        ss.SetBaselineTfFactors(0.0F, 0.0F);
        for (int i = 1; i < 1000; i++)
        {
            AssertEquals("tf: i=" + i, d.Tf(i), s.Tf(i), 0.0F);
        }

        ss.SetBaselineTfFactors(1.0F, 0.0F);
        for (int i = 1; i < 1000; i++)
        {
            AssertTrue("tf: i=" + i + " : d=" + d.Tf(i) + " < s=" + s.Tf(i), d.Tf(i) < s.Tf(i));
        }

        ss.SetBaselineTfFactors(1.0F, 6.0F);
        for (int i = 1; i <= 6; i++)
        {
            AssertEquals("tf flat1: i=" + i, 1.0F, s.Tf(i), 0.0F);
        }

        ss.SetBaselineTfFactors(2.0F, 6.0F);
        for (int i = 1; i <= 6; i++)
        {
            AssertEquals("tf flat2: i=" + i, 2.0F, s.Tf(i), 0.0F);
        }

        for (int i = 6; i <= 1000; i++)
        {
            AssertTrue("tf: i=" + i + " : s=" + s.Tf(i) + " < d=" + d.Tf(i), s.Tf(i) < d.Tf(i));
        }

        // stupidity
        AssertEquals("tf zero", 0.0F, s.Tf(0), 0.0F);
    }

    public virtual void TestHyperbolicSweetSpot()
    {
        SweetSpotSimilarity ss = new AnonymousSweetSpotSimilarity();
        ss.SetHyperbolicTfFactors(3.3F, 7.7F, Math.E, 5.0F);
        TFIDFSimilarity s = ss;
        for (int i = 1; i <= 1000; i++)
        {
            AssertTrue("MIN tf: i=" + i + " : s=" + s.Tf(i), 3.3F <= s.Tf(i));
            AssertTrue("MAX tf: i=" + i + " : s=" + s.Tf(i), s.Tf(i) <= 7.7F);
        }

        AssertEquals("MID tf", 3.3F + (7.7F - 3.3F) / 2.0F, s.Tf(5), 0.00001F);
        // stupidity
        AssertEquals("tf zero", 0.0F, s.Tf(0), 0.0F);
    }

    private sealed class AnonymousSweetSpotSimilarity : SweetSpotSimilarity
    {
        public override float Tf(float freq)
        {
            return HyperbolicTf(freq);
        }
    }
}