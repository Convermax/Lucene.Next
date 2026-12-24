using J2N;
using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util.Quantization;
using static Lucene.Util.Quantization.OptimizedScalarQuantizer;
using static Lucene.Util.Quantization.QuantizedByteVectorValues;

namespace Lucene.Codecs.Lucene104;

/// <summary>
/// The off-heap scalar-quantized values cache the record of the last ordinal read by {@code
/// vectorValue()}. Reading the corrective terms of another ordinal must not overwrite that cache.
/// </summary>
public class TestOffHeapScalarQuantizedVectorValues : LuceneTestCase
{
    private static readonly int DIMS = 4;
    private static readonly int NUM_VECTORS = 2;
    private static readonly ScalarEncoding ENCODING = ScalarEncoding.UNSIGNED_BYTE;
    private static readonly VectorSimilarityFunction SIMILARITY = VectorSimilarityFunction.DOT_PRODUCT;

    public virtual void TestQuantizedValuesKeepCachedCorrectiveTerms()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (IndexInput data = WriteRecords(dir))
        {
            // the quantizer and the scorer are not used by the methods under test
            OffHeapScalarQuantizedVectorValues values = new OffHeapScalarQuantizedVectorValues.DenseOffHeapVectorValues(DIMS, NUM_VECTORS, new float[DIMS], 0F, null, ENCODING, SIMILARITY, null, data);
            values.VectorValue(0);
            AssertEquals(Corrections(1), values.GetCorrectiveTerms(1));
            AssertEquals(Corrections(0), values.GetCorrectiveTerms(0));
        }
    }

    public virtual void TestFloatValuesKeepCachedCorrectiveTerms()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (IndexInput data = WriteRecords(dir))
        {
            OffHeapScalarQuantizedFloatVectorValues values = OffHeapScalarQuantizedFloatVectorValues.Load(DenseConfiguration(dir), DIMS, NUM_VECTORS, ENCODING, SIMILARITY, null, new float[DIMS], 0, data.Length(), data);
            values.VectorValue(0);
            AssertEquals(Corrections(1), values.GetCorrectiveTerms(1));
            AssertEquals(Corrections(0), values.GetCorrectiveTerms(0));
        }
    }

    public virtual void TestFloat16ValuesKeepCachedCorrectiveTerms()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (IndexInput data = WriteRecords(dir))
        {
            OffHeapScalarQuantizedFloat16VectorValues values = OffHeapScalarQuantizedFloat16VectorValues.Load(DenseConfiguration(dir), DIMS, NUM_VECTORS, ENCODING, SIMILARITY, null, new float[DIMS], 0, data.Length(), data);
            values.VectorValue(0);
            AssertEquals(Corrections(1), values.GetCorrectiveTerms(1));
            AssertEquals(Corrections(0), values.GetCorrectiveTerms(0));
        }
    }

    /// <summary>
    /// Distinct corrective terms for each ordinal.
    /// </summary>
    private static QuantizationResult Corrections(int ord)
    {
        return new QuantizationResult(ord + 1, 10 * (ord + 1), 100 * (ord + 1), 1000 * (ord + 1));
    }

    /// <summary>
    /// Writes one record per ordinal: the packed vector, then its corrective terms.
    /// </summary>
    private static IndexInput WriteRecords(Lucene.Store.Directory dir)
    {
        using (Lucene.Store.IndexOutput @out = dir.CreateOutput("vectors", IOContext.DEFAULT))
        {
            for (int ord = 0; ord < NUM_VECTORS; ord++)
            {
                for (int i = 0; i < ENCODING.GetDocPackedLength(DIMS); i++)
                {
                    @out.WriteByte((byte)(ord + 1));
                }

                QuantizationResult c = Corrections(ord);
                @out.WriteInt(FloatUtils.FloatToIntBits(c.lowerInterval));
                @out.WriteInt(FloatUtils.FloatToIntBits(c.upperInterval));
                @out.WriteInt(FloatUtils.FloatToIntBits(c.additionalCorrection));
                @out.WriteInt(c.quantizedComponentSum);
            }
        }

        return dir.OpenInput("vectors", IOContext.DEFAULT);
    }

    /// <summary>
    /// A configuration for a field where every document has a vector.
    /// </summary>
    private static OrdToDocDISIReaderConfiguration DenseConfiguration(Lucene.Store.Directory dir)
    {
        using (Lucene.Store.IndexOutput meta = dir.CreateOutput("meta", IOContext.DEFAULT))
        {
            OrdToDocDISIReaderConfiguration.WriteStoredMeta(16, meta, null, NUM_VECTORS, NUM_VECTORS, null);
        }

        using (IndexInput meta = dir.OpenInput("meta", IOContext.DEFAULT))
        {
            return OrdToDocDISIReaderConfiguration.FromStoredMeta(meta, NUM_VECTORS);
        }
    }
}
