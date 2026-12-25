using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// This class stores streams of information per term without knowing the size of the stream ahead of
/// time. Each stream typically encodes one level of information like term frequency per document or
/// term proximity. Internally this class allocates a linked list of slices that can be read by a
/// <see cref="ByteSliceReader"/> for each term. Terms are first deduplicated in a <see cref="BytesRefHash"/>
/// once this is done internal data-structures point to the current offset of each stream that can be
/// written to.
/// </summary>
internal abstract class TermsHashPerField : IComparable<TermsHashPerField>
{
    private static readonly int HASH_INIT_SIZE = 4;
    private readonly TermsHashPerField nextPerField;
    private readonly IntBlockPool intPool;
    internal readonly ByteBlockPool bytePool;
    private readonly ByteSlicePool slicePool;
    // for each term we store an integer per stream that points into the bytePool above
    // the address is updated once data is written to the stream to point to the next free offset
    // in the terms stream. The start address for the stream is stored in
    // postingsArray.byteStarts[termId]
    // This is initialized in the #addTerm method, either to a brand new per term stream if the term
    // is new or
    // to the addresses where the term stream was written to when we saw it the last time.
    private int[] termStreamAddressBuffer;
    private int streamAddressOffset;
    private readonly int streamCount;
    private readonly string fieldName;
    internal readonly IndexOptions indexOptions;
    /* This stores the actual term bytes for postings and offsets into the parent hash in the case that this
     * TermsHashPerField is hashing term vectors.*/
    private readonly BytesRefHash bytesHash;
    internal ParallelPostingsArray postingsArray;
    // only with assert
    private int lastDocID;
    /// <summary>
    /// streamCount: how many streams this field stores per term. E.g. doc(+freq) is 1 stream,
    /// prox+offset is a second.
    /// </summary>
    internal TermsHashPerField(int streamCount, IntBlockPool intPool, ByteBlockPool bytePool, ByteBlockPool termBytePool, Counter bytesUsed, TermsHashPerField nextPerField, string fieldName, IndexOptions indexOptions)
    {
        this.intPool = intPool;
        this.bytePool = bytePool;
        this.slicePool = new ByteSlicePool(bytePool);
        this.streamCount = streamCount;
        this.fieldName = fieldName;
        this.nextPerField = nextPerField;
        if (Asserts.Enabled && !(indexOptions != IndexOptions.NONE))
            throw new InvalidOperationException("indexOptions!=IndexOptions.NONE");
        this.indexOptions = indexOptions;
        PostingsBytesStartArray byteStarts = new PostingsBytesStartArray(this, bytesUsed);
        bytesHash = new BytesRefHash(termBytePool, HASH_INIT_SIZE, byteStarts);
    }

    internal virtual void Reset()
    {
        bytesHash.Clear(false);
        sortedTermIDs = null;
        if (nextPerField != null)
        {
            nextPerField.Reset();
        }
    }

    internal void InitReader(ByteSliceReader reader, int termID, int stream)
    {
        if (Asserts.Enabled && !(stream < streamCount))
            throw new InvalidOperationException("stream<streamCount");
        int streamStartOffset = postingsArray.addressOffset[termID];
        int[] streamAddressBuffer = intPool.buffers[streamStartOffset >> IntBlockPool.INT_BLOCK_SHIFT];
        int offsetInAddressBuffer = streamStartOffset & IntBlockPool.INT_BLOCK_MASK;
        reader.Init(bytePool, postingsArray.byteStarts[termID] + stream * ByteSlicePool.FIRST_LEVEL_SIZE, streamAddressBuffer[offsetInAddressBuffer + stream]);
    }

    private int[] sortedTermIDs;
    /// <summary>
    /// Collapse the hash table and sort in-place; also sets this.sortedTermIDs to the results This
    /// method must not be called twice unless <see cref="Reset()"/> or <see cref="ReinitHash()"/> was called.
    /// </summary>
    internal void SortTerms()
    {
        if (Asserts.Enabled && !(sortedTermIDs == null))
            throw new InvalidOperationException("sortedTermIDs==null");
        sortedTermIDs = bytesHash.Sort();
    }

    /// <summary>
    /// Returns the sorted term IDs. <see cref="SortTerms()"/> must be called before
    /// </summary>
    internal int[] GetSortedTermIDs()
    {
        if (Asserts.Enabled && !(sortedTermIDs != null))
            throw new InvalidOperationException("sortedTermIDs!=null");
        return sortedTermIDs;
    }

    internal void ReinitHash()
    {
        sortedTermIDs = null;
        bytesHash.Reinit();
    }

    private bool doNextCall;
    // Secondary entry point (for 2nd & subsequent TermsHash),
    // because token text has already been "interned" into
    // textStart, so we hash by textStart.  term vectors use
    // this API.
    private void Add(int textStart, int docID)
    {
        int termID = bytesHash.AddByPoolOffset(textStart);
        if (termID >= 0)
        {
            // New posting
            // First time we are seeing this token since we last
            // flushed the hash.
            InitStreamSlices(termID, docID);
        }
        else
        {
            PositionStreamSlice(termID, docID);
        }
    }

    /// <summary>
    /// Called when we first encounter a new term. We must allocate slices to store the postings (vInt
    /// compressed doc/freq/prox), and also the int pointers to where (in our <see cref="ByteBlockPool"/>
    /// storage) the postings for this term begin.
    /// </summary>
    private void InitStreamSlices(int termID, int docID)
    {
        // Init stream slices
        if (streamCount + intPool.intUpto > IntBlockPool.INT_BLOCK_SIZE)
        {
            // not enough space remaining in this buffer -- jump to next buffer and lose this remaining
            // piece
            intPool.NextBuffer();
        }

        if (ByteBlockPool.BYTE_BLOCK_SIZE - bytePool.byteUpto < (2 * streamCount) * ByteSlicePool.FIRST_LEVEL_SIZE)
        {
            // can we fit at least one byte per stream in the current buffer, if not allocate a new one
            bytePool.NextBuffer();
        }

        termStreamAddressBuffer = intPool.buffer;
        streamAddressOffset = intPool.intUpto;
        // advance the pool to reserve the N streams for this term
        intPool.intUpto += streamCount;
        postingsArray.addressOffset[termID] = streamAddressOffset + intPool.intOffset;
        for (int i = 0; i < streamCount; i++)
        {
            // initialize each stream with a slice we start with ByteBlockPool.FIRST_LEVEL_SIZE)
            // and grow as we need more space. see ByteBlockPool.LEVEL_SIZE_ARRAY
            int upto = slicePool.NewSlice(ByteSlicePool.FIRST_LEVEL_SIZE);
            termStreamAddressBuffer[streamAddressOffset + i] = upto + bytePool.byteOffset;
        }

        postingsArray.byteStarts[termID] = termStreamAddressBuffer[streamAddressOffset];
        NewTerm(termID, docID);
    }

    private bool AssertDocId(int docId)
    {
        if (Asserts.Enabled && !(docId >= lastDocID))
            throw new InvalidOperationException("docID must be >= " + lastDocID + " but was: " + docId);
        lastDocID = docId;
        return true;
    }

    /// <summary>
    /// Called once per inverted token. This is the primary entry point (for first TermsHash); postings
    /// use this API.
    /// </summary>
    internal virtual void Add(BytesRef termBytes, int docID)
    {
        if (Asserts.Enabled && !AssertDocId(docID))
            throw new InvalidOperationException("AssertDocId(docID)");
        // We are first in the chain so we must "intern" the
        // term text into textStart address
        // Get the text & hash of this term.
        int termID = bytesHash.Add(termBytes);
        if (termID >= 0)
        {
            // New posting
            // Init stream slices
            InitStreamSlices(termID, docID);
        }
        else
        {
            try
            {
                termID = PositionStreamSlice(termID, docID);
            }
            catch (DuplicateTermException e)
            {
                throw new DuplicateTermException(e.GetMessage() + " '" + termBytes.Utf8ToString() + "'");
            }
        }

        if (doNextCall)
        {
            nextPerField.Add(postingsArray.textStarts[termID], docID);
        }
    }

    private int PositionStreamSlice(int termID, int docID)
    {
        termID = (-termID) - 1;
        int intStart = postingsArray.addressOffset[termID];
        termStreamAddressBuffer = intPool.buffers[intStart >> IntBlockPool.INT_BLOCK_SHIFT];
        streamAddressOffset = intStart & IntBlockPool.INT_BLOCK_MASK;
        AddTerm(termID, docID);
        return termID;
    }

    internal void WriteByte(int stream, byte b)
    {
        int streamAddress = streamAddressOffset + stream;
        int upto = termStreamAddressBuffer[streamAddress];
        byte[] bytes = bytePool.GetBuffer(upto >> ByteBlockPool.BYTE_BLOCK_SHIFT);
        if (Asserts.Enabled && !(bytes != null))
            throw new InvalidOperationException("bytes!=null");
        int offset = upto & ByteBlockPool.BYTE_BLOCK_MASK;
        if (bytes[offset] != 0)
        {
            // End of slice; allocate a new one
            offset = slicePool.AllocSlice(bytes, offset);
            bytes = bytePool.buffer;
            termStreamAddressBuffer[streamAddress] = offset + bytePool.byteOffset;
        }

        bytes[offset] = b;
        termStreamAddressBuffer[streamAddress]++;
    }

    internal void WriteBytes(int stream, byte[] b, int offset, int len)
    {
        int end = offset + len;
        int streamAddress = streamAddressOffset + stream;
        int upto = termStreamAddressBuffer[streamAddress];
        byte[] slice = bytePool.GetBuffer(upto >> ByteBlockPool.BYTE_BLOCK_SHIFT);
        if (Asserts.Enabled && !(slice != null))
            throw new InvalidOperationException("slice!=null");
        int sliceOffset = upto & ByteBlockPool.BYTE_BLOCK_MASK;
        while (slice[sliceOffset] == 0 && offset < end)
        {
            slice[sliceOffset++] = b[offset++];
            termStreamAddressBuffer[streamAddress]++;
        }

        while (offset < end)
        {
            int offsetAndLength = slicePool.AllocKnownSizeSlice(slice, sliceOffset);
            sliceOffset = offsetAndLength >> 8;
            int sliceLength = offsetAndLength & 0xff;
            slice = bytePool.buffer;
            int writeLength = Math.Min(sliceLength - 1, end - offset);
            Array.Copy(b, offset, slice, sliceOffset, writeLength);
            sliceOffset += writeLength;
            offset += writeLength;
            termStreamAddressBuffer[streamAddress] = sliceOffset + bytePool.byteOffset;
        }
    }

    internal void WriteVInt(int stream, int i)
    {
        if (Asserts.Enabled && !(stream < streamCount))
            throw new InvalidOperationException("stream<streamCount");
        while ((i & ~0x7F) != 0)
        {
            WriteByte(stream, (byte)((i & 0x7f) | 0x80));
            i >>>= 7;
        }

        WriteByte(stream, (byte)i);
    }

    internal TermsHashPerField GetNextPerField()
    {
        return nextPerField;
    }

    internal string GetFieldName()
    {
        return fieldName;
    }

    private sealed class PostingsBytesStartArray : BytesRefHash.BytesStartArray
    {
        private readonly TermsHashPerField perField;
        private readonly Counter bytesUsed;
        internal PostingsBytesStartArray(TermsHashPerField perField, Counter bytesUsed)
        {
            this.perField = perField;
            this.bytesUsed = bytesUsed;
        }

        public override int[] Init()
        {
            if (perField.postingsArray == null)
            {
                perField.postingsArray = perField.CreatePostingsArray(2);
                perField.NewPostingsArray();
                bytesUsed.AddAndGet(perField.postingsArray.size * (long)perField.postingsArray.BytesPerPosting());
            }

            return perField.postingsArray.textStarts;
        }

        public override int[] Grow()
        {
            ParallelPostingsArray postingsArray = perField.postingsArray;
            int oldSize = perField.postingsArray.size;
            postingsArray = perField.postingsArray = postingsArray.Grow();
            perField.NewPostingsArray();
            bytesUsed.AddAndGet(postingsArray.BytesPerPosting() * (long)(postingsArray.size - oldSize));
            return postingsArray.textStarts;
        }

        public override int[] Clear()
        {
            if (perField.postingsArray != null)
            {
                bytesUsed.AddAndGet(-(perField.postingsArray.size * perField.postingsArray.BytesPerPosting()));
                perField.postingsArray = null;
                perField.NewPostingsArray();
            }

            return null;
        }

        public override Counter BytesUsed()
        {
            return bytesUsed;
        }
    }

    public int CompareTo(TermsHashPerField other)
    {
        return string.CompareOrdinal(fieldName, other.fieldName);
    }

    /// <summary>
    /// Finish adding all instances of this field to the current document.
    /// </summary>
    internal virtual void Finish()
    {
        if (nextPerField != null)
        {
            nextPerField.Finish();
        }
    }

    internal int GetNumTerms()
    {
        return bytesHash.Size();
    }

    /// <summary>
    /// Start adding a new field instance; first is true if this is the first time this field name was
    /// seen in the document.
    /// </summary>
    internal virtual bool Start(IIndexableField field, bool first)
    {
        if (nextPerField != null)
        {
            doNextCall = nextPerField.Start(field, first);
        }

        return true;
    }

    /// <summary>
    /// Called when a term is seen for the first time.
    /// </summary>
    internal abstract void NewTerm(int termID, int docID);
    /// <summary>
    /// Called when a previously seen term is seen again.
    /// </summary>
    internal abstract void AddTerm(int termID, int docID);
    /// <summary>
    /// Called when the postings array is initialized or resized.
    /// </summary>
    internal abstract void NewPostingsArray();
    /// <summary>
    /// Creates a new postings array of the specified size.
    /// </summary>
    internal abstract ParallelPostingsArray CreatePostingsArray(int size);
    internal class DuplicateTermException : InvalidOperationException
    {
        internal DuplicateTermException(string msg) : base(msg)
        {
        }
    }
}
