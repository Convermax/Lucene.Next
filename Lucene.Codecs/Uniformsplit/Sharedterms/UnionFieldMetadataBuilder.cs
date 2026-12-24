using J2N;
using Lucene.Util;

namespace Lucene.Codecs.Uniformsplit.Sharedterms;

public class UnionFieldMetadataBuilder
{
    private long dictionaryStartFP;
    private long minStartBlockFP;
    private long maxEndBlockFP;
    private BytesRef maxLastTerm;
    public UnionFieldMetadataBuilder()
    {
        dictionaryStartFP = -1;
        minStartBlockFP = long.MaxValue;
        maxEndBlockFP = long.MinValue;
    }

    public virtual UnionFieldMetadataBuilder AddFieldMetadata(FieldMetadata fieldMetadata)
    {
        if (Asserts.Enabled && !(dictionaryStartFP == -1 || dictionaryStartFP == fieldMetadata.GetDictionaryStartFP()))
            throw new InvalidOperationException("dictionaryStartFP==-1||dictionaryStartFP==fieldMetadata.GetDictionaryStartFP()");
        dictionaryStartFP = fieldMetadata.GetDictionaryStartFP();
        minStartBlockFP = Math.Min(minStartBlockFP, fieldMetadata.GetFirstBlockStartFP());
        maxEndBlockFP = Math.Max(maxEndBlockFP, fieldMetadata.GetLastBlockStartFP());
        if (maxLastTerm == null || maxLastTerm.CompareTo(fieldMetadata.GetLastTerm()) < 0)
        {
            maxLastTerm = fieldMetadata.GetLastTerm();
        }

        return this;
    }

    public virtual FieldMetadata Build()
    {
        if (maxLastTerm == null)
        {
            throw new InvalidOperationException("no field metadata was provided");
        }

        return new FieldMetadata(dictionaryStartFP, minStartBlockFP, maxEndBlockFP, maxLastTerm);
    }
}
