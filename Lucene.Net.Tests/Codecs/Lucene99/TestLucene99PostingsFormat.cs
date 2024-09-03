using static Org.Apache.Lucene.Codecs.Lucene99.Lucene99ScoreSkipReader;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Lucene90.Blocktree;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Lucene99;
public class TestLucene99PostingsFormat : BasePostingsFormatTestCase
{
    private readonly Codec codec = TestUtil.AlwaysPostingsFormat(new Lucene99PostingsFormat());
    protected override Codec GetCodec()
    {
        return codec;
    }

    /// <summary>
    /// Make sure the final sub-block(s) are not skipped.
    /// </summary>
    public virtual void TestFinalBlock()
    {
        Org.Apache.Lucene.Store.Directory d = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        for (int i = 0; i < 25; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("field", Character.ToString((char)((97 + i))), Field.Store.NO));
            doc.Add(NewStringField("field", "z" + Character.ToString((char)((97 + i))), Field.Store.NO));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.Leaves().Count);
        FieldReader field = (FieldReader)(r.Leaves()[0].Reader().Terms("field"));
        // terms (prefix z):
        Stats stats = field.GetStats();
        AssertEquals(0, stats.floorBlockCount);
        AssertEquals(2, stats.nonFloorBlockCount);
        r.Dispose();
        w.Dispose();
        d.Dispose();
    }

    private void ShouldFail(int minItemsInBlock, int maxItemsInBlock)
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new Lucene99PostingsFormat(minItemsInBlock, maxItemsInBlock);
        }));
    }

    public virtual void TestInvalidBlockSizes()
    {
        ShouldFail(0, 0);
        ShouldFail(10, 8);
        ShouldFail(-1, 10);
        ShouldFail(10, -1);
        ShouldFail(10, 12);
    }

    public virtual void TestImpactSerialization()
    {
        // omit norms and omit freqs
        DoTestImpactSerialization(Collections.SingletonList(new Org.Apache.Lucene.Index.Impact(1, 1)));
        // omit freqs
        DoTestImpactSerialization(Collections.SingletonList(new Org.Apache.Lucene.Index.Impact(1, 42)));
        // omit freqs with very large norms
        DoTestImpactSerialization(Collections.SingletonList(new Org.Apache.Lucene.Index.Impact(1, -100)));
        // omit norms
        DoTestImpactSerialization(Collections.SingletonList(new Org.Apache.Lucene.Index.Impact(30, 1)));
        // omit norms with large freq
        DoTestImpactSerialization(Collections.SingletonList(new Org.Apache.Lucene.Index.Impact(500, 1)));
        // freqs and norms, basic
        DoTestImpactSerialization(Arrays.AsList(new Org.Apache.Lucene.Index.Impact(1, 7), new Org.Apache.Lucene.Index.Impact(3, 9), new Org.Apache.Lucene.Index.Impact(7, 10), new Org.Apache.Lucene.Index.Impact(15, 11), new Org.Apache.Lucene.Index.Impact(20, 13), new Org.Apache.Lucene.Index.Impact(28, 14)));
        // freqs and norms, high values
        DoTestImpactSerialization(Arrays.AsList(new Org.Apache.Lucene.Index.Impact(2, 2), new Org.Apache.Lucene.Index.Impact(10, 10), new Org.Apache.Lucene.Index.Impact(12, 50), new Org.Apache.Lucene.Index.Impact(50, -100), new Org.Apache.Lucene.Index.Impact(1000, -80), new Org.Apache.Lucene.Index.Impact(1005, -3)));
    }

    private void DoTestImpactSerialization(IList<Org.Apache.Lucene.Index.Impact> impacts)
    {
        CompetitiveImpactAccumulator acc = new CompetitiveImpactAccumulator();
        foreach (Org.Apache.Lucene.Index.Impact impact in impacts)
        {
            acc.Add(impact.freq, impact.norm);
        }

        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT))
            {
                Lucene99SkipWriter.WriteImpacts(acc, @out);
            }

            using (IndexInput @in = dir.OpenInput("foo", IOContext.DEFAULT))
            {
                byte[] b = new byte[Math.ToIntExact(@in.Length())];
                @in.ReadBytes(b, 0, b.Length);
                IList<Org.Apache.Lucene.Index.Impact> impacts2 = ReadImpacts(new ByteArrayDataInput(b), new MutableImpactList());
                AssertEquals(impacts, impacts2);
            }
        }
    }

    protected override void SubCheckBinarySearch(Org.Apache.Lucene.Index.TermsEnum termsEnum)
    {
        // termsEnum.term should be the next leaf block's first entry.
        AssertEquals(TermsEnum.SeekStatus.NOT_FOUND, termsEnum.SeekCeil(new BytesRef("10004a")));
        AssertEquals(termsEnum.Term(), new BytesRef("100051"));
    }
}