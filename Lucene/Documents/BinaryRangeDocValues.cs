using Lucene.Index;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// A binary representation of a range that wraps a BinaryDocValues field
/// </summary>
public class BinaryRangeDocValues : BinaryDocValues
{
    private readonly BinaryDocValues @in;
    private byte[] packedValue;
    private readonly int numDims;
    private readonly int numBytesPerDimension;
    private int docID = -1;
    /// <summary>
    /// Constructor for BinaryRangeDocValues
    /// </summary>
    /// <param name = "in">the binary doc values source field</param>
    /// <param name = "numDims">the number of dimensions in each doc values field</param>
    /// <param name = "numBytesPerDimension">size of each dimension (2 * encoded value size)</param>
    public BinaryRangeDocValues(BinaryDocValues @in, int numDims, int numBytesPerDimension)
    {
        if (Asserts.Enabled && !(@in != null))
            throw new InvalidOperationException("@in!=null");
        this.@in = @in;
        this.numBytesPerDimension = numBytesPerDimension;
        this.numDims = numDims;
        this.packedValue = new byte[2 * numDims * numBytesPerDimension];
    }

    public override int NextDoc()
    {
        docID = @in.NextDoc();
        if (docID != NO_MORE_DOCS)
        {
            DecodeRanges();
        }

        return docID;
    }

    public override int DocID()
    {
        return @in.DocID();
    }

    public override long Cost()
    {
        return @in.Cost();
    }

    public override int Advance(int target)
    {
        int res = @in.Advance(target);
        if (res != NO_MORE_DOCS)
        {
            DecodeRanges();
        }

        return res;
    }

    public override bool AdvanceExact(int target)
    {
        bool res = @in.AdvanceExact(target);
        if (res)
        {
            DecodeRanges();
        }

        return res;
    }

    public override BytesRef BinaryValue()
    {
        return @in.BinaryValue();
    }

    /// <summary>
    /// Gets the packed value that represents this range
    /// </summary>
    /// <returns>the packed value that represents this range</returns>
    public virtual byte[] GetPackedValue()
    {
        return packedValue;
    }

    private void DecodeRanges()
    {
        BytesRef bytesRef = @in.BinaryValue();
        // We reuse the existing allocated memory for packed values since all docvalues in this iterator
        // should be exactly same in indexed structure, hence the byte representations in length should
        // be identical
        Array.Copy(bytesRef.bytes, bytesRef.offset, packedValue, 0, 2 * numDims * numBytesPerDimension);
    }
}
