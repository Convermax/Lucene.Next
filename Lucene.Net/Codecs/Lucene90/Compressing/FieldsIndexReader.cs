using static Org.Apache.Lucene.Codecs.Lucene90.Compressing.FieldsIndexWriter;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util.Packed;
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

namespace Org.Apache.Lucene.Codecs.Lucene90.Compressing;
internal sealed class FieldsIndexReader : FieldsIndex
{
    private readonly int maxDoc;
    private readonly int blockShift;
    private readonly int numChunks;
    private readonly DirectMonotonicReader.Meta docsMeta;
    private readonly DirectMonotonicReader.Meta startPointersMeta;
    private readonly IndexInput indexInput;
    private readonly long docsStartPointer, docsEndPointer, startPointersStartPointer, startPointersEndPointer;
    private readonly DirectMonotonicReader docs, startPointers;
    private readonly long maxPointer;
    internal FieldsIndexReader(Org.Apache.Lucene.Store.Directory dir, string name, string suffix, string extension, string codecName, byte[] id, IndexInput metaIn, Org.Apache.Lucene.Store.IOContext context)
    {
        maxDoc = metaIn.ReadInt();
        blockShift = metaIn.ReadInt();
        numChunks = metaIn.ReadInt();
        docsStartPointer = metaIn.ReadLong();
        docsMeta = DirectMonotonicReader.LoadMeta(metaIn, numChunks, blockShift);
        docsEndPointer = startPointersStartPointer = metaIn.ReadLong();
        startPointersMeta = DirectMonotonicReader.LoadMeta(metaIn, numChunks, blockShift);
        startPointersEndPointer = metaIn.ReadLong();
        maxPointer = metaIn.ReadLong();
        indexInput = dir.OpenInput(IndexFileNames.SegmentFileName(name, suffix, extension), context.WithReadAdvice(ReadAdvice.RANDOM_PRELOAD));
        bool success = false;
        try
        {
            CodecUtil.CheckIndexHeader(indexInput, codecName + "Idx", VERSION_START, VERSION_CURRENT, id, suffix);
            CodecUtil.RetrieveChecksum(indexInput);
            success = true;
        }
        finally
        {
            if (success == false)
            {
                indexInput.Dispose();
            }
        }

        RandomAccessInput docsSlice = indexInput.RandomAccessSlice(docsStartPointer, docsEndPointer - docsStartPointer);
        RandomAccessInput startPointersSlice = indexInput.RandomAccessSlice(startPointersStartPointer, startPointersEndPointer - startPointersStartPointer);
        docs = DirectMonotonicReader.GetInstance(docsMeta, docsSlice);
        startPointers = DirectMonotonicReader.GetInstance(startPointersMeta, startPointersSlice);
    }

    private FieldsIndexReader(FieldsIndexReader other)
    {
        maxDoc = other.maxDoc;
        numChunks = other.numChunks;
        blockShift = other.blockShift;
        docsMeta = other.docsMeta;
        startPointersMeta = other.startPointersMeta;
        indexInput = other.indexInput.Clone();
        docsStartPointer = other.docsStartPointer;
        docsEndPointer = other.docsEndPointer;
        startPointersStartPointer = other.startPointersStartPointer;
        startPointersEndPointer = other.startPointersEndPointer;
        maxPointer = other.maxPointer;
        RandomAccessInput docsSlice = indexInput.RandomAccessSlice(docsStartPointer, docsEndPointer - docsStartPointer);
        RandomAccessInput startPointersSlice = indexInput.RandomAccessSlice(startPointersStartPointer, startPointersEndPointer - startPointersStartPointer);
        docs = DirectMonotonicReader.GetInstance(docsMeta, docsSlice);
        startPointers = DirectMonotonicReader.GetInstance(startPointersMeta, startPointersSlice);
    }

    public override void Dispose()
    {
        indexInput.Dispose();
    }

    internal override long GetBlockID(int docID)
    {
        Objects.CheckIndex(docID, maxDoc);
        long blockIndex = docs.BinarySearch(0, numChunks, docID);
        if (blockIndex < 0)
        {
            blockIndex = -2 - blockIndex;
        }

        return blockIndex;
    }

    internal override long GetBlockStartPointer(long blockIndex)
    {
        return startPointers[blockIndex];
    }

    internal override long GetBlockLength(long blockIndex)
    {
        long endPointer;
        if (blockIndex == numChunks - 1)
        {
            endPointer = maxPointer;
        }
        else
        {
            endPointer = startPointers[blockIndex + 1];
        }

        return endPointer - GetBlockStartPointer(blockIndex);
    }

    public override FieldsIndex Clone()
    {
        try
        {
            return new FieldsIndexReader(this);
        }
        catch (System.IO.IOException e)
        {
            throw new System.IO.IOException(e);
        }
    }

    public long GetMaxPointer()
    {
        return maxPointer;
    }

    internal override void CheckIntegrity()
    {
        CodecUtil.ChecksumEntireFile(indexInput);
    }
}