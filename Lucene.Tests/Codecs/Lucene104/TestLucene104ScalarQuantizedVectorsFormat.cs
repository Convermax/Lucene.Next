using static Lucene.Codecs.Lucene104.Lucene104ScalarQuantizedVectorsFormat;
using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Codecs.Lucene95;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util.Quantization;
using static Lucene.Util.Quantization.QuantizedByteVectorValues;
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

using static System.MatcherAssert.Matchers;
namespace Lucene.Codecs.Lucene104;
public class TestLucene104ScalarQuantizedVectorsFormat : BaseKnnVectorsFormatTestCase
{
    private ScalarEncoding encoding;
    private KnnVectorsFormat format;
    [Before]
    public override void SetUp()
    {
        var encodingValues = Enum.GetValues<ScalarEncoding>();
        encoding = encodingValues[Random().NextInt(encodingValues.Length)];
        format = new Lucene104ScalarQuantizedVectorsFormat(encoding);
        base.SetUp();
    }

    protected override Codec GetCodec()
    {
        return TestUtil.AlwaysKnnVectorsFormat(format);
    }

    public virtual void TestSearch()
    {
        string fieldName = "field";
        int numVectors = Random().NextInt(99, 500);
        int dims = Random().NextInt(4, 65);
        float[] vector = RandomVector(dims);
        VectorSimilarityFunction similarityFunction = RandomSimilarity();
        KnnFloatVectorField knnField = new KnnFloatVectorField(fieldName, vector, similarityFunction);
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < numVectors; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    knnField.SetVectorValue(RandomVector(dims));
                    doc.Add(knnField);
                    w.AddDocument(doc);
                }

                w.Commit();
                using (IndexReader reader = DirectoryReader.Open(w))
                {
                    IndexSearcher searcher = new IndexSearcher(reader);
                    int k = Random().NextInt(5, 50);
                    float[] queryVector = RandomVector(dims);
                    Query q = new KnnFloatVectorQuery(fieldName, queryVector, k);
                    TopDocs collectedDocs = searcher.Search(q, k);
                    AssertEquals(k, collectedDocs.totalHits.value);
                    AssertEquals(TotalHits.Relation.EQUAL_TO, collectedDocs.totalHits.relation);
                }
            }
        }
    }

    public virtual void TestToString()
    {
        FilterCodec customCodec = new AnonymousFilterCodec("foo", Codec.GetDefault());
        string expectedPattern = "Lucene104ScalarQuantizedVectorsFormat(" + "name=Lucene104ScalarQuantizedVectorsFormat, " + "encoding=UNSIGNED_BYTE, " + "flatVectorScorer=Lucene104ScalarQuantizedVectorScorer(nonQuantizedDelegate={0}()), " + "rawVectorFormat=Lucene99FlatVectorsFormat(vectorsScorer={1}()))";
        var defaultScorer = String.Format(Locale.ROOT, expectedPattern, "DefaultFlatVectorScorer", "DefaultFlatVectorScorer");
        var memSegScorer = String.Format(Locale.ROOT, expectedPattern, "Lucene99MemorySegmentFlatVectorsScorer", "Lucene99MemorySegmentFlatVectorsScorer");
        AssertThat(customCodec.KnnVectorsFormat().ToString(), Is(OneOf(defaultScorer, memSegScorer)));
    }

    private sealed class AnonymousFilterCodec : FilterCodec
    {
        public AnonymousFilterCodec(string name, Codec @delegate) : base(name, @delegate)
        {
        }

        public override KnnVectorsFormat KnnVectorsFormat()
        {
            return new Lucene104ScalarQuantizedVectorsFormat();
        }
    }

    public override void TestRandomWithUpdatesAndGraph()
    {
    }

    public override void TestSearchWithVisitedLimit()
    {
    }

    public virtual void TestQuantizedVectorsWriteAndRead()
    {
        string fieldName = "field";
        int numVectors = Random().NextInt(99, 500);
        int dims = Random().NextInt(4, 65);
        float[] vector = RandomVector(dims);
        VectorSimilarityFunction similarityFunction = RandomSimilarity();
        KnnFloatVectorField knnField = new KnnFloatVectorField(fieldName, vector, similarityFunction);
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                for (int i = 0; i < numVectors; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    knnField.SetVectorValue(RandomVector(dims));
                    doc.Add(knnField);
                    w.AddDocument(doc);
                    if (i % 101 == 0)
                    {
                        w.Commit();
                    }
                }

                w.Commit();
                w.ForceMerge(1);
                using (IndexReader reader = DirectoryReader.Open(w))
                {
                    LeafReader r = GetOnlyLeafReader(reader);
                    FloatVectorValues vectorValues = r.GetFloatVectorValues(fieldName);
                    AssertEquals(vectorValues.Size(), numVectors);
                    QuantizedByteVectorValues qvectorValues = ((Lucene104ScalarQuantizedVectorsReader.ScalarQuantizedVectorValues)(vectorValues)).GetQuantizedVectorValues();
                    float[] centroid = qvectorValues.GetCentroid();
                    AssertEquals(centroid.Length, dims);
                    OptimizedScalarQuantizer quantizer = new OptimizedScalarQuantizer(similarityFunction);
                    byte[] scratch = new byte[encoding.GetDiscreteDimensions(dims)];
                    byte[] expectedVector = new byte[encoding.GetDocPackedLength(scratch.Length)];
                    if (similarityFunction == VectorSimilarityFunction.COSINE)
                    {
                        vectorValues = new Lucene104ScalarQuantizedVectorsWriter.NormalizedFloatVectorValues(vectorValues);
                    }

                    KnnVectorValues.DocIndexIterator docIndexIterator = vectorValues.GetEnumerator();
                    while (docIndexIterator.NextDoc() != NO_MORE_DOCS)
                    {
                        OptimizedScalarQuantizer.QuantizationResult corrections = quantizer.ScalarQuantize(vectorValues.VectorValue(docIndexIterator.Index()), scratch, encoding.GetBits(), centroid);
                        switch (encoding)
                        {
                            case ScalarEncoding.UNSIGNED_BYTE:
                            case ScalarEncoding.SEVEN_BIT:
                                Array.Copy(scratch, 0, expectedVector, 0, dims);
                                break;
                            case ScalarEncoding.PACKED_NIBBLE:
                                OffHeapScalarQuantizedVectorValues.PackNibbles(scratch, expectedVector);
                                break;
                            case ScalarEncoding.SINGLE_BIT_QUERY_NIBBLE:
                                OptimizedScalarQuantizer.PackAsBinary(scratch, expectedVector);
                                break;
                            case ScalarEncoding.DIBIT_QUERY_NIBBLE:
                                OptimizedScalarQuantizer.TransposeDibit(scratch, expectedVector);
                                break;
                        }

                        AssertArrayEquals(expectedVector, qvectorValues.VectorValue(docIndexIterator.Index()));
                        var actualCorrections = qvectorValues.GetCorrectiveTerms(docIndexIterator.Index());
                        AssertEquals(corrections.lowerInterval, actualCorrections.lowerInterval, 0.00001F);
                        AssertEquals(corrections.upperInterval, actualCorrections.upperInterval, 0.00001F);
                        AssertEquals(corrections.additionalCorrection, actualCorrections.additionalCorrection, 0.00001F);
                        AssertEquals(corrections.quantizedComponentSum, actualCorrections.quantizedComponentSum);
                    }
                }
            }
        }
    }

    protected override bool SupportsFloatVectorFallback()
    {
        return true;
    }

    protected override int GetQuantizationBits()
    {
        return encoding.GetBits();
    }

    /// <summary>
    /// Simulates empty raw vectors by modifying index files.
    /// </summary>
    protected override void SimulateEmptyRawVectors(Lucene.Store.Directory dir)
    {
        string[] indexFiles = dir.ListAll();
        string RAW_VECTOR_EXTENSION = "vec";
        string VECTOR_META_EXTENSION = "vemf";
        foreach (string file in indexFiles)
        {
            if (file.EndsWith("." + RAW_VECTOR_EXTENSION))
            {
                ReplaceWithEmptyVectorFile(dir, file);
            }
            else if (file.EndsWith("." + VECTOR_META_EXTENSION))
            {
                UpdateVectorMetadataFile(dir, file);
            }
        }
    }

    /// <summary>
    /// Replaces a raw vector file with an empty one that has valid header/footer.
    /// </summary>
    private void ReplaceWithEmptyVectorFile(Lucene.Store.Directory dir, string fileName)
    {
        byte[] indexHeader;
        using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
        {
            indexHeader = CodecUtil.ReadIndexHeader(@in);
        }

        dir.DeleteFile(fileName);
        using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
        {
            // Write header
            @out.WriteBytes(indexHeader, 0, indexHeader.Length);
            // Write footer (no content in between)
            CodecUtil.WriteFooter(@out);
        }
    }

    /// <summary>
    /// Updates vector metadata file to indicate zero vector length.
    /// </summary>
    private void UpdateVectorMetadataFile(Lucene.Store.Directory dir, string fileName)
    {
        // Read original metadata
        byte[] indexHeader;
        int fieldNumber, vectorEncoding, vectorSimilarityFunction, dimension;
        long vectorStartPos;
        using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
        {
            indexHeader = CodecUtil.ReadIndexHeader(@in);
            fieldNumber = @in.ReadInt();
            vectorEncoding = @in.ReadInt();
            vectorSimilarityFunction = @in.ReadInt();
            vectorStartPos = @in.ReadVLong();
            // Skip original vector length
            @in.ReadVLong();
            dimension = @in.ReadVInt();
        }

        // Create updated metadata file
        dir.DeleteFile(fileName);
        using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
        {
            // Write header
            @out.WriteBytes(indexHeader, 0, indexHeader.Length);
            // Write metadata with zero vector length
            @out.WriteInt(fieldNumber);
            @out.WriteInt(vectorEncoding);
            @out.WriteInt(vectorSimilarityFunction);
            @out.WriteVLong(vectorStartPos);
            // Set vector length to 0
            @out.WriteVLong(0);
            @out.WriteVInt(dimension);
            @out.WriteInt(0);
            // Write configuration
            OrdToDocDISIReaderConfiguration.WriteStoredMeta(DIRECT_MONOTONIC_BLOCK_SHIFT, @out, null, 0, 0, null);
            // Mark end of fields and write footer
            @out.WriteInt(-1);
            CodecUtil.WriteFooter(@out);
        }
    }
}