namespace Lucene.Util.Quantization;

/// <summary>
/// A version of <see cref="BaseQuantizedByteVectorValues"/>, but additionally retrieving score correction
/// offset for Scalar quantization scores.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class LegacyQuantizedByteVectorValues : BaseQuantizedByteVectorValues
{
    public virtual ScalarQuantizer ScalarQuantizer
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    public abstract float GetScoreCorrectionConstant(int ord);
    public override LegacyQuantizedByteVectorValues Copy()
    {
        return this;
    }
}
