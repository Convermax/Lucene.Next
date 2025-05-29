using static Org.Apache.Lucene.Tests.Index.BaseKnnVectorsFormatTestCase;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Lucene100;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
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

namespace Org.Apache.Lucene.Codecs.Bitvectors;
public class TestHnswBitVectorsFormat : BaseIndexFileFormatTestCase
{
    protected override Codec GetCodec()
    {
        return new AnonymousLucene100Codec();
    }

    private sealed class AnonymousLucene100Codec : Lucene100Codec
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return new HnswBitVectorsFormat();
        }
    }

    protected override void AddRandomFields(Org.Apache.Lucene.Document.Document doc)
    {
        doc.Add(new KnnByteVectorField("v2", RandomVector8(30), VectorSimilarityFunction.DOT_PRODUCT));
    }

    public virtual void TestFloatVectorFails()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new KnnFloatVectorField("f", new float[4], VectorSimilarityFunction.DOT_PRODUCT));
            ArgumentException e = ExpectThrows(typeof(ArgumentException), (() => w.AddDocument(doc)));
            e.GetMessage().Contains("HnswBitVectorsFormat only supports BYTE encoding");
        }
    }

    public virtual void TestIndexAndSearchBitVectors()
    {
        byte[][] vectors = new byte[][]
        {
            new byte[]
            {
                (byte)(0b10101110),
                (byte)(0b01010111)
            },
            new byte[]
            {
                (byte)(0b11111000),
                (byte)(0b00001111)
            },
            new byte[]
            {
                (byte)(0b11001100),
                (byte)(0b00110011)
            },
            new byte[]
            {
                (byte)(0b11111111),
                (byte)(0b00000000)
            },
            new byte[]
            {
                (byte)(0b00000000),
                (byte)(0b00000000)
            }
        };
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            int id = 0;
            foreach (byte[] vector in vectors)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new KnnByteVectorField("v1", vector, VectorSimilarityFunction.DOT_PRODUCT));
                doc.Add(new StringField("id", Convert.ToString(id++), Field.Store.YES));
                w.AddDocument(doc);
            }

            w.Commit();
            w.ForceMerge(1);
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                LeafReader r = GetOnlyLeafReader(reader);
                TopKnnCollector collector = new TopKnnCollector(3, int.MaxValue);
                r.SearchNearestVectors("v1", vectors[0], collector, null);
                TopDocs topDocs = collector.TopDocs();
                AssertEquals(3, topDocs.scoreDocs.Length);
                StoredFields fields = r.StoredFields();
                AssertEquals("0", fields.Document(topDocs.scoreDocs[0].doc)["id"]);
                AssertEquals(1.0, topDocs.scoreDocs[0].score, 1E-12);
                AssertEquals("2", fields.Document(topDocs.scoreDocs[1].doc)["id"]);
                AssertEquals(0.625, topDocs.scoreDocs[1].score, 1E-12);
                AssertEquals("1", fields.Document(topDocs.scoreDocs[2].doc)["id"]);
                AssertEquals(0.5625, topDocs.scoreDocs[2].score, 1E-12);
            }
        }
    }

    public virtual void TestToString()
    {
        FilterCodec customCodec = new AnonymousFilterCodec("foo", Codec.GetDefault());
        string expectedString = "HnswBitVectorsFormat(name=HnswBitVectorsFormat, maxConn=10, beamWidth=20, flatVectorFormat=Lucene99FlatVectorsFormat(vectorsScorer=FlatBitVectorsScorer()))";
        AssertEquals(expectedString, customCodec.KnnVectorsFormat().ToString());
    }

    private sealed class AnonymousFilterCodec : FilterCodec
    {
        public override KnnVectorsFormat KnnVectorsFormat()
        {
            return new HnswBitVectorsFormat(10, 20);
        }
    }

    public virtual void TestLimits()
    {
        ExpectThrows(typeof(ArgumentException), (() => new HnswBitVectorsFormat(-1, 20)));
        ExpectThrows(typeof(ArgumentException), (() => new HnswBitVectorsFormat(0, 20)));
        ExpectThrows(typeof(ArgumentException), (() => new HnswBitVectorsFormat(20, 0)));
        ExpectThrows(typeof(ArgumentException), (() => new HnswBitVectorsFormat(20, -1)));
        ExpectThrows(typeof(ArgumentException), (() => new HnswBitVectorsFormat(512 + 1, 20)));
        ExpectThrows(typeof(ArgumentException), (() => new HnswBitVectorsFormat(20, 3201)));
    }
}