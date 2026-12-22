using Lucene.Codecs;
using Lucene.Codecs.Lucene103.Blocktree;
using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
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

namespace Lucene.Codecs.Lucene104;
public class TestLucene104PostingsFormat : BasePostingsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return TestUtil.AlwaysPostingsFormat(new Lucene104PostingsFormat());
    }

    public virtual void TestVInt15()
    {
        byte[] bytes = new byte[5];
        ByteArrayDataOutput @out = new ByteArrayDataOutput(bytes);
        ByteArrayDataInput @in = new ByteArrayDataInput();
        foreach (int i in new int[]
        {
            0,
            1,
            127,
            128,
            32767,
            32768,
            int.MaxValue
        }

        )
        {
            @out.Reset(bytes);
            Lucene104PostingsWriter.WriteVInt15(@out, i);
            @in.Reset(bytes, 0, @out.GetPosition());
            AssertEquals(i, Lucene104PostingsReader.ReadVInt15(@in));
            AssertEquals(@out.GetPosition(), @in.GetPosition());
        }
    }

    public virtual void TestVLong15()
    {
        byte[] bytes = new byte[9];
        ByteArrayDataOutput @out = new ByteArrayDataOutput(bytes);
        ByteArrayDataInput @in = new ByteArrayDataInput();
        foreach (long i in new long[]
        {
            0,
            1,
            127,
            128,
            32767,
            32768,
            int.MaxValue,
            long.MaxValue
        }

        )
        {
            @out.Reset(bytes);
            Lucene104PostingsWriter.WriteVLong15(@out, i);
            @in.Reset(bytes, 0, @out.GetPosition());
            AssertEquals(i, Lucene104PostingsReader.ReadVLong15(@in));
            AssertEquals(@out.GetPosition(), @in.GetPosition());
        }
    }

    /// <summary>
    /// Make sure the final sub-block(s) are not skipped.
    /// </summary>
    public virtual void TestFinalBlock()
    {
        Lucene.Store.Directory d = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(d, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        for (int i = 0; i < 25; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("field", Convert.ToString((char)((97 + i))), Field.Store.NO));
            doc.Add(NewStringField("field", "z" + Convert.ToString((char)((97 + i))), Field.Store.NO));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.Leaves().Count);
        FieldReader field = (FieldReader)(r.Leaves()[0].Reader().Terms("field"));
        // We should see exactly two blocks: one root block (prefix empty string) and one block for z*
        // terms (prefix z):
        Stats stats = field.GetStats();
        AssertEquals(0, stats.floorBlockCount);
        AssertEquals(2, stats.nonFloorBlockCount);
        r.Dispose();
        w.Dispose();
        d.Dispose();
    }

    public virtual void TestImpactSerialization()
    {
        // omit norms and omit freqs
        DoTestImpactSerialization(Collections.SingletonList(new Lucene.Codecs.Impact(1, 1L)));
        // omit freqs
        DoTestImpactSerialization(Collections.SingletonList(new Lucene.Codecs.Impact(1, 42L)));
        // omit freqs with very large norms
        DoTestImpactSerialization(Collections.SingletonList(new Lucene.Codecs.Impact(1, -100L)));
        // omit norms
        DoTestImpactSerialization(Collections.SingletonList(new Lucene.Codecs.Impact(30, 1L)));
        // omit norms with large freq
        DoTestImpactSerialization(Collections.SingletonList(new Lucene.Codecs.Impact(500, 1L)));
        // freqs and norms, basic
        DoTestImpactSerialization(DummyArrays.AsList(new Lucene.Codecs.Impact(1, 7L), new Lucene.Codecs.Impact(3, 9L), new Lucene.Codecs.Impact(7, 10L), new Lucene.Codecs.Impact(15, 11L), new Lucene.Codecs.Impact(20, 13L), new Lucene.Codecs.Impact(28, 14L)));
        // freqs and norms, high values
        DoTestImpactSerialization(DummyArrays.AsList(new Lucene.Codecs.Impact(2, 2L), new Lucene.Codecs.Impact(10, 10L), new Lucene.Codecs.Impact(12, 50L), new Lucene.Codecs.Impact(50, -100L), new Lucene.Codecs.Impact(1000, -80L), new Lucene.Codecs.Impact(1005, -3L)));
    }

    private void DoTestImpactSerialization(IList<Lucene.Codecs.Impact> impacts)
    {
        CompetitiveImpactAccumulator acc = new CompetitiveImpactAccumulator();
        foreach (Lucene.Codecs.Impact impact in impacts)
        {
            acc.Add(impact.freq, impact.norm);
        }

        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT))
            {
                Lucene104PostingsWriter.WriteImpacts(acc.GetCompetitiveFreqNormPairs(), @out);
            }

            using (IndexInput @in = dir.OpenInput("foo", IOContext.DEFAULT))
            {
                byte[] b = new byte[checked((int)@in.Length())];
                @in.ReadBytes(b, 0, b.Length);
                FreqAndNormBuffer impactBuffer = new FreqAndNormBuffer();
                impactBuffer.GrowNoCopy(impacts.Count + Random().NextInt(3));
                impactBuffer = Lucene104PostingsReader.ReadImpacts(new ByteArrayDataInput(b), impactBuffer);
                IList<Lucene.Codecs.Impact> impacts2 = new List<Lucene.Codecs.Impact>();
                for (int i = 0; i < impactBuffer.size; ++i)
                {
                    impacts2.Add(new Lucene.Codecs.Impact(impactBuffer.freqs[i], impactBuffer.norms[i]));
                }
            }
        }
    }
}