namespace Lucene.Util.Quantization;

public abstract class LegacyQuantizedByteVectorValues : BaseQuantizedByteVectorValues
{
    public virtual ScalarQuantizer GetScalarQuantizer()
    {
        throw new NotSupportedException();
    }

    public abstract float GetScoreCorrectionConstant(int ord);
    public override LegacyQuantizedByteVectorValues Copy()
    {
        return this;
    }
}
