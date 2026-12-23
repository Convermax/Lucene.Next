using Lucene.Codecs.Lucene90;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util.Packed;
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

namespace Lucene.Codecs.Lucene95;
public class OrdToDocDISIReaderConfiguration
{
    /// <summary>
    /// Writes out the docsWithField and ordToDoc mapping to the outputMeta and vectorData
    /// respectively. This is in adherence to the Lucene95HnswVectorsFormat.
    /// 
    /// <p>Within outputMeta the format is as follows:
    /// 
    /// <ul>
    ///   <li><b>[int8]</b> if equals to -2, empty - no vector values. If equals to -1, dense – all
    ///       documents have values for a field. If equals to 0, sparse – some documents missing
    ///       values.
    ///   <li>DocIds were encoded by {@link IndexedDISI#writeBitSet(DocIdSetIterator, IndexOutput,
    ///       byte)}
    ///   <li>OrdToDoc was encoded by {@link lucene.util.packed.DirectMonotonicWriter}, note
    ///       that only in sparse case
    /// </ul>
    /// 
    /// <p>Within the vectorData the format is as follows:
    /// 
    /// <ul>
    ///   <li>DocIds encoded by {@link IndexedDISI#writeBitSet(DocIdSetIterator, IndexOutput, byte)},
    ///       note that only in sparse case
    ///   <li>OrdToDoc was encoded by {@link lucene.util.packed.DirectMonotonicWriter}, note
    ///       that only in sparse case
    /// </ul>
    /// </summary>
    /// <param name = "outputMeta">the outputMeta</param>
    /// <param name = "vectorData">the vectorData</param>
    /// <param name = "count">the count of docs with vectors</param>
    /// <param name = "maxDoc">the maxDoc for the index</param>
    /// <param name = "docsWithField">the docs contaiting a vector field</param>
    /// <exception cref = "IOException">thrown when writing data fails to either output</exception>
    public static void WriteStoredMeta(int directMonotonicBlockShift, Lucene.Store.IndexOutput outputMeta, Lucene.Store.IndexOutput vectorData, int count, int maxDoc, DocsWithFieldSet docsWithField)
    {
        if (count == 0)
        {
            // docsWithFieldOffset
            outputMeta.WriteLong(-2);
            // docsWithFieldLength
            outputMeta.WriteLong(0L);
            // jumpTableEntryCount
            outputMeta.WriteShort((short)(-1));
            // denseRankPower
            outputMeta.WriteByte(unchecked((byte)(-1)));
        }
        else if (count == maxDoc)
        {
            // docsWithFieldOffset
            outputMeta.WriteLong(-1);
            // docsWithFieldLength
            outputMeta.WriteLong(0L);
            // jumpTableEntryCount
            outputMeta.WriteShort((short)(-1));
            // denseRankPower
            outputMeta.WriteByte(unchecked((byte)(-1)));
        }
        else
        {
            long offset = vectorData.GetFilePointer();
            // docsWithFieldOffset
            outputMeta.WriteLong(offset);
            short jumpTableEntryCount = IndexedDISI.WriteBitSet(docsWithField.GetEnumerator(), vectorData, IndexedDISI.DEFAULT_DENSE_RANK_POWER);
            // docsWithFieldLength
            outputMeta.WriteLong(vectorData.GetFilePointer() - offset);
            outputMeta.WriteShort(jumpTableEntryCount);
            outputMeta.WriteByte(IndexedDISI.DEFAULT_DENSE_RANK_POWER);
            // write ordToDoc mapping
            long start = vectorData.GetFilePointer();
            outputMeta.WriteLong(start);
            outputMeta.WriteVInt(directMonotonicBlockShift);
            // dense case and empty case do not need to store ordToMap mapping
            DirectMonotonicWriter ordToDocWriter = DirectMonotonicWriter.GetInstance(outputMeta, vectorData, count, directMonotonicBlockShift);
            DocIdSetIterator iterator = docsWithField.GetEnumerator();
            for (int doc = iterator.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = iterator.NextDoc())
            {
                ordToDocWriter.Add(doc);
            }

            ordToDocWriter.Finish();
            outputMeta.WriteLong(vectorData.GetFilePointer() - start);
        }
    }

    /// <summary>
    /// Reads in the necessary fields stored in the outputMeta to configure {@link
    /// DirectMonotonicReader} and {@link IndexedDISI}.
    /// </summary>
    /// <param name = "inputMeta">the inputMeta, previously written to via {@link #writeStoredMeta(int,
    ///     IndexOutput, IndexOutput, int, int, DocsWithFieldSet)}</param>
    /// <param name = "size">The number of vectors</param>
    /// <returns>the configuration required to read sparse vectors</returns>
    /// <exception cref = "IOException">thrown when reading data fails</exception>
    public static OrdToDocDISIReaderConfiguration FromStoredMeta(IndexInput inputMeta, int size)
    {
        long docsWithFieldOffset = inputMeta.ReadLong();
        long docsWithFieldLength = inputMeta.ReadLong();
        short jumpTableEntryCount = inputMeta.ReadShort();
        byte denseRankPower = inputMeta.ReadByte();
        long addressesOffset = 0;
        int blockShift = 0;
        DirectMonotonicReader.Meta meta = null;
        long addressesLength = 0;
        if (docsWithFieldOffset > -1)
        {
            addressesOffset = inputMeta.ReadLong();
            blockShift = inputMeta.ReadVInt();
            meta = DirectMonotonicReader.LoadMeta(inputMeta, size, blockShift);
            addressesLength = inputMeta.ReadLong();
        }

        return new OrdToDocDISIReaderConfiguration(size, jumpTableEntryCount, addressesOffset, addressesLength, docsWithFieldOffset, docsWithFieldLength, denseRankPower, meta);
    }

    internal readonly int size;
    // the following four variables used to read docIds encoded by IndexDISI
    // special values of docsWithFieldOffset are -1 and -2
    // -1 : dense
    // -2 : empty
    // other: sparse
    internal readonly short jumpTableEntryCount;
    internal readonly long docsWithFieldOffset, docsWithFieldLength;
    internal readonly byte denseRankPower;
    // the following four variables used to read ordToDoc encoded by DirectMonotonicWriter
    // note that only spare case needs to store ordToDoc
    internal readonly long addressesOffset, addressesLength;
    internal readonly DirectMonotonicReader.Meta meta;
    internal OrdToDocDISIReaderConfiguration(int size, short jumpTableEntryCount, long addressesOffset, long addressesLength, long docsWithFieldOffset, long docsWithFieldLength, byte denseRankPower, DirectMonotonicReader.Meta meta)
    {
        this.size = size;
        this.jumpTableEntryCount = jumpTableEntryCount;
        this.addressesOffset = addressesOffset;
        this.addressesLength = addressesLength;
        this.docsWithFieldOffset = docsWithFieldOffset;
        this.docsWithFieldLength = docsWithFieldLength;
        this.denseRankPower = denseRankPower;
        this.meta = meta;
    }

    /// <summary>
    /// </summary>
    /// <param name = "dataIn">the dataIn</param>
    /// <returns>the IndexedDISI for sparse values</returns>
    /// <exception cref = "IOException">thrown when reading data fails</exception>
    public virtual IndexedDISI GetIndexedDISI(IndexInput dataIn)
    {
        if (Asserts.Enabled && !(docsWithFieldOffset > -1))
            throw new InvalidOperationException("docsWithFieldOffset>-1");
        return new IndexedDISI(dataIn, docsWithFieldOffset, docsWithFieldLength, jumpTableEntryCount, denseRankPower, size);
    }

    /// <summary>
    /// </summary>
    /// <param name = "dataIn">the dataIn</param>
    /// <returns>the DirectMonotonicReader for sparse values</returns>
    /// <exception cref = "IOException">thrown when reading data fails</exception>
    public virtual DirectMonotonicReader GetDirectMonotonicReader(IndexInput dataIn)
    {
        if (Asserts.Enabled && !(docsWithFieldOffset > -1))
            throw new InvalidOperationException("docsWithFieldOffset>-1");
        RandomAccessInput addressesData = dataIn.RandomAccessSlice(addressesOffset, addressesLength);
        return DirectMonotonicReader.GetInstance(meta, addressesData);
    }

    /// <summary>
    /// </summary>
    /// <returns>If true, the field is empty, no vector values. If false, the field is either dense or
    ///     sparse.</returns>
    public virtual bool IsEmpty()
    {
        return docsWithFieldOffset == -2;
    }

    /// <summary>
    /// </summary>
    /// <returns>If true, the field is dense, all documents have values for a field. If false, the field
    ///     is sparse, some documents missing values.</returns>
    public virtual bool IsDense()
    {
        return docsWithFieldOffset == -1;
    }

    /// <returns>the number of documents that have a value for the field</returns>
    public virtual int Size()
    {
        return size;
    }
}