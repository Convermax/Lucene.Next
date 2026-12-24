using Lucene.Codecs;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// This class is passed each token produced by the analyzer on each field during indexing, and it
/// stores these tokens in a hash table, and allocates separate byte streams per token. Consumers of
/// this class, eg <see cref="FreqProxTermsWriter"/> and <see cref="TermVectorsConsumer"/>, write their own byte
/// streams under each term.
/// </summary>
internal abstract class TermsHash
{
    internal readonly TermsHash nextTermsHash;
    internal readonly IntBlockPool intPool;
    internal readonly ByteBlockPool bytePool;
    internal ByteBlockPool termBytePool;
    internal readonly Counter bytesUsed;
    internal TermsHash(IntBlockPool.Allocator intBlockAllocator, ByteBlockPool.Allocator byteBlockAllocator, Counter bytesUsed, TermsHash nextTermsHash)
    {
        this.nextTermsHash = nextTermsHash;
        this.bytesUsed = bytesUsed;
        intPool = new IntBlockPool(intBlockAllocator);
        bytePool = new ByteBlockPool(byteBlockAllocator);
        if (nextTermsHash != null)
        {
            // We are primary
            termBytePool = bytePool;
            nextTermsHash.termBytePool = bytePool;
        }
    }

    public virtual void Abort()
    {
        try
        {
            Reset();
        }
        finally
        {
            if (nextTermsHash != null)
            {
                nextTermsHash.Abort();
            }
        }
    }

    // Clear all state
    internal virtual void Reset()
    {
        // we don't reuse so we drop everything and don't fill with 0
        intPool.Reset(false, false);
        bytePool.Reset(false, false);
    }

    internal virtual void Flush(Dictionary<string, TermsHashPerField> fieldsToFlush, SegmentWriteState state, Sorter.DocMap sortMap, NormsProducer norms)
    {
        if (nextTermsHash != null)
        {
            Dictionary<string, TermsHashPerField> nextChildFields = new Dictionary<string, TermsHashPerField>();
            foreach (KeyValuePair<string, TermsHashPerField> entry in fieldsToFlush.EntrySet())
            {
                nextChildFields.Put(entry.GetKey(), entry.GetValue().GetNextPerField());
            }

            nextTermsHash.Flush(nextChildFields, state, sortMap, norms);
        }
    }

    internal abstract TermsHashPerField AddField(FieldInvertState fieldInvertState, FieldInfo fieldInfo);
    internal virtual void FinishDocument(int docID)
    {
        if (nextTermsHash != null)
        {
            nextTermsHash.FinishDocument(docID);
        }
    }

    internal virtual void StartDocument()
    {
        if (nextTermsHash != null)
        {
            nextTermsHash.StartDocument();
        }
    }
}
