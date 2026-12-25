using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util.Quantization;
using static Lucene.Util.Quantization.OptimizedScalarQuantizer;

namespace Lucene.Codecs.Lucene104;

/// <summary>
/// The off-heap scalar-quantized values cache the record of the last ordinal read by {@code
/// vectorValue()}. Reading the corrective terms of another ordinal must not overwrite that cache.
/// </summary>
public class TestOffHeapScalarQuantizedVectorValues : LuceneTestCase
{
    private static readonly int Dims = 4;
    private static readonly int NumVectors = 2;
    private static readonly ScalarEncoding encoding = ScalarEncoding.UnsignedByte;
    private static readonly VectorSimilarityFunction similarity = VectorSimilarityFunction.DotProduct;

    public virtual void TestQuantizedValuesKeepCachedCorrectiveTerms()
    {
        using (Directory dir = NewDirectory())
        using (IndexInput data = WriteRecords(dir))
        {
            // the quantizer and the scorer are not used by the methods under test
            OffHeapScalarQuantizedVectorValues values = new OffHeapScalarQuantizedVectorValues.DenseOffHeapVectorValues(Dims, NumVectors, new float[Dims], 0F, null, encoding, similarity, null, data);
            values.GetVectorValue(0);
            AssertEquals(Corrections(1), values.GetCorrectiveTerms(1));
            AssertEquals(Corrections(0), values.GetCorrectiveTerms(0));
        }
    }

    public virtual void TestFloatValuesKeepCachedCorrectiveTerms()
    {
        using (Directory dir = NewDirectory())
        using (IndexInput data = WriteRecords(dir))
        {
            OffHeapScalarQuantizedFloatVectorValues values = OffHeapScalarQuantizedFloatVectorValues.Load(DenseConfiguration(dir), Dims, NumVectors, encoding, similarity, null, new float[Dims], 0, data.Length, data);
            values.GetVectorValue(0);
            AssertEquals(Corrections(1), values.GetCorrectiveTerms(1));
            AssertEquals(Corrections(0), values.GetCorrectiveTerms(0));
        }
    }

    public virtual void TestFloat16ValuesKeepCachedCorrectiveTerms()
    {
        using (Directory dir = NewDirectory())
        using (IndexInput data = WriteRecords(dir))
        {
            OffHeapScalarQuantizedFloat16VectorValues values = OffHeapScalarQuantizedFloat16VectorValues.Load(DenseConfiguration(dir), Dims, NumVectors, encoding, similarity, null, new float[Dims], 0, data.Length, data);
            values.GetVectorValue(0);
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
    private static IndexInput WriteRecords(Directory dir)
    {
        using (IndexOutput @out = dir.CreateOutput("vectors", IOContext.Default))
        {
            for (int ord = 0; ord < NumVectors; ord++)
            {
                for (int i = 0; i < encoding.GetDocPackedLength(Dims); i++)
                {
                    @out.WriteByte((byte)(ord + 1));
                }

                QuantizationResult c = Corrections(ord);
                @out.WriteInt(FloatUtils.FloatToIntBits(c.LowerInterval));
                @out.WriteInt(FloatUtils.FloatToIntBits(c.UpperInterval));
                @out.WriteInt(FloatUtils.FloatToIntBits(c.AdditionalCorrection));
                @out.WriteInt(c.QuantizedComponentSum);
            }
        }

        return dir.OpenInput("vectors", IOContext.Default);
    }

    /// <summary>
    /// A configuration for a field where every document has a vector.
    /// </summary>
    private static OrdToDocDISIReaderConfiguration DenseConfiguration(Directory dir)
    {
        using (IndexOutput meta = dir.CreateOutput("meta", IOContext.Default))
        {
            OrdToDocDISIReaderConfiguration.WriteStoredMeta(16, meta, null, NumVectors, NumVectors, null);
        }

        using (IndexInput meta = dir.OpenInput("meta", IOContext.Default))
        {
            return OrdToDocDISIReaderConfiguration.FromStoredMeta(meta, NumVectors);
        }
    }
}
