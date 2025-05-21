using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Util.Fst;
internal sealed class NodeHash<T>
{
    // we move it to fallback
    private PagedGrowableHash primaryTable;
    // fallback table
    private readonly long ramLimitBytes;
    // (compared to e.g. LinkedHashMap) LRU behaviour.  fallbackTable is read-only.
    private PagedGrowableHash fallbackTable;
    private readonly FSTCompiler<T> fstCompiler;
    private readonly FST.Arc<T> scratchArc = new FST.Arc();
    // store the last fallback table node length in getFallback()
    private int lastFallbackNodeLength;
    // store the last fallback table hashtable slot in getFallback()
    private long lastFallbackHashSlot;
    /// <summary>
    /// ramLimitMB is the max RAM we can use for recording suffixes. If we hit this limit, the least
    /// recently used suffixes are discarded, and the FST is no longer minimalI. Still, larger
    /// ramLimitMB will make the FST smaller (closer to minimal).
    /// </summary>
    public NodeHash(FSTCompiler<T> fstCompiler, double ramLimitMB)
    {
        if (ramLimitMB <= 0)
        {
            throw new ArgumentException("ramLimitMB must be > 0; got: " + ramLimitMB);
        }

        double asBytes = ramLimitMB * 1024 * 1024;
        if (asBytes >= long.MaxValue)
        {
            // quietly truncate to long.MaxValue in bytes too
            ramLimitBytes = long.MaxValue;
        }
        else
        {
            ramLimitBytes = (long)(asBytes);
        }

        primaryTable = new PagedGrowableHash();
        this.fstCompiler = fstCompiler;
    }

    private long GetFallback(FSTCompiler.UnCompiledNode<T> nodeIn, long hash)
    {
        this.lastFallbackNodeLength = -1;
        this.lastFallbackHashSlot = -1;
        if (fallbackTable == null)
        {
            // no fallback yet (primary table is not yet large enough to swap)
            return 0;
        }

        long hashSlot = hash & fallbackTable.mask;
        int c = 0;
        while (true)
        {
            long nodeAddress = fallbackTable.GetNodeAddress(hashSlot);
            if (nodeAddress == 0)
            {
                // not found
                return 0;
            }
            else
            {
                int length = fallbackTable.NodesEqual(nodeIn, nodeAddress, hashSlot);
                if (length != -1)
                {
                    // store the node length for further use
                    this.lastFallbackNodeLength = length;
                    this.lastFallbackHashSlot = hashSlot;
                    // frozen version of this node is already here
                    return nodeAddress;
                }
            }

            // quadratic probe (but is it, really?)
            hashSlot = (hashSlot + (++c)) & fallbackTable.mask;
        }
    }

    public long Add(FSTCompiler.UnCompiledNode<T> nodeIn)
    {
        long hash = Hash(nodeIn);
        long hashSlot = hash & primaryTable.mask;
        int c = 0;
        while (true)
        {
            long nodeAddress = primaryTable.GetNodeAddress(hashSlot);
            if (nodeAddress == 0)
            {
                // node is not in primary table; is it in fallback table?
                nodeAddress = GetFallback(nodeIn, hash);
                if (nodeAddress != 0)
                {
                    if (!(lastFallbackHashSlot != -1 && lastFallbackNodeLength != -1))
                        Debug.Fail("lastFallbackHashSlot!=-1&&lastFallbackNodeLength!=-1");
                    // it was already in fallback -- promote to primary
                    primaryTable.SetNodeAddress(hashSlot, nodeAddress);
                    primaryTable.CopyFallbackNodeBytes(hashSlot, fallbackTable, lastFallbackHashSlot, lastFallbackNodeLength);
                }
                else
                {
                    // freeze & add
                    nodeAddress = fstCompiler.AddNode(nodeIn);
                    // at 0:
                    if (!(nodeAddress != FST.FINAL_END_NODE && nodeAddress != FST.NON_FINAL_END_NODE))
                        Debug.Fail("nodeAddress!=FST.FINAL_END_NODE&&nodeAddress!=FST.NON_FINAL_END_NODE");
                    primaryTable.SetNodeAddress(hashSlot, nodeAddress);
                    primaryTable.CopyNodeBytes(hashSlot, fstCompiler.scratchBytes.GetBytes(), fstCompiler.scratchBytes.GetPosition());
                    // confirm frozen hash and unfrozen hash are the same
                    if (!(primaryTable.Hash(nodeAddress, hashSlot) == hash))
                        Debug.Fail("mismatch frozenHash=" + primaryTable.Hash(nodeAddress, hashSlot) + " vs hash=" + hash);
                }

                // computation is pessimistic
                long copiedBytes = primaryTable.copiedNodes.GetPosition();
                long ramBytesUsed = primaryTable.count * 2 * PackedInts.BitsRequired(nodeAddress) / 8 + primaryTable.count * 2 * PackedInts.BitsRequired(copiedBytes) / 8 + copiedBytes;
                // divide limit by 2 because fallback gets half the RAM and primary gets the other half
                if (ramBytesUsed >= ramLimitBytes / 2)
                {
                    // primary if we encounter it again
                    fallbackTable = primaryTable;
                    //       to reduce GC load
                    primaryTable = new PagedGrowableHash(nodeAddress, Math.Max(16, primaryTable.fstNodeAddress.Count));
                }
                else if (primaryTable.count > primaryTable.fstNodeAddress.Count * (2F / 3))
                {
                    // rehash at 2/3 occupancy
                    primaryTable.Rehash(nodeAddress);
                }

                return nodeAddress;
            }
            else if (primaryTable.NodesEqual(nodeIn, nodeAddress, hashSlot) != -1)
            {
                // same node (in frozen form) is already in primary table
                return nodeAddress;
            }

            // quadratic probe (but is it, really?)
            hashSlot = (hashSlot + (++c)) & primaryTable.mask;
        }
    }

    // to the frozen case (below)!!
    private long Hash(FSTCompiler.UnCompiledNode<T> node)
    {
        int PRIME = 31;
        long h = 0;
        // TODO: maybe if number of arcs is high we can safely subsample?
        for (int arcIdx = 0; arcIdx < node.numArcs; arcIdx++)
        {
            FSTCompiler.Arc<T> arc = node.arcs[arcIdx];
            h = PRIME * h + arc.label;
            long n = ((FSTCompiler.CompiledNode)(arc.target)).node;
            h = PRIME * h + (int)((n ^ (n >> 32)));
            h = PRIME * h + arc.output.GetHashCode();
            h = PRIME * h + arc.nextFinalOutput.GetHashCode();
            if (arc.isFinal)
            {
                h += 17;
            }
        }

        return h;
    }

    /// <summary>
    /// Inner class because it needs access to hash function and FST bytes.
    /// </summary>
    internal class PagedGrowableHash
    {
        // storing the FST node address where the position is the masked hash of the node arcs
        private PagedGrowableWriter fstNodeAddress;
        // address
        private PagedGrowableWriter copiedNodeAddress;
        private long count;
        private long mask;
        // each node will be written subsequently
        private readonly ByteBlockPool copiedNodes;
        // or comparing if a frozen and unfrozen nodes are equal
        private readonly ByteBlockPoolReverseBytesReader bytesReader;
        // block size when just a few elements were written to it
        private static readonly int BLOCK_SIZE_BYTES = 1 << 18;
        public PagedGrowableHash()
        {
            fstNodeAddress = new PagedGrowableWriter(16, BLOCK_SIZE_BYTES, 8, PackedInts.COMPACT);
            copiedNodeAddress = new PagedGrowableWriter(16, BLOCK_SIZE_BYTES, 8, PackedInts.COMPACT);
            mask = 15;
            copiedNodes = new ByteBlockPool(new ByteBlockPool.DirectAllocator());
            bytesReader = new ByteBlockPoolReverseBytesReader(copiedNodes);
        }

        public PagedGrowableHash(long lastNodeAddress, long size)
        {
            fstNodeAddress = new PagedGrowableWriter(size, BLOCK_SIZE_BYTES, PackedInts.BitsRequired(lastNodeAddress), PackedInts.COMPACT);
            copiedNodeAddress = new PagedGrowableWriter(size, BLOCK_SIZE_BYTES, 8, PackedInts.COMPACT);
            mask = size - 1;
            if (!((mask & size) == 0))
                Debug.Fail("size must be a power-of-2; got size=" + size + " mask=" + mask);
            copiedNodes = new ByteBlockPool(new ByteBlockPool.DirectAllocator());
            bytesReader = new ByteBlockPoolReverseBytesReader(copiedNodes);
        }

        /// <summary>
        /// Get the copied bytes at the provided hash slot
        /// </summary>
        /// <param name = "hashSlot">the hash slot to read from</param>
        /// <param name = "length">the number of bytes to read</param>
        /// <returns>the copied byte array</returns>
        public virtual byte[] GetBytes(long hashSlot, int length)
        {
            long address = copiedNodeAddress[hashSlot];
            if (!(address - length + 1 >= 0))
                Debug.Fail("address-length+1>=0");
            byte[] buf = new byte[length];
            copiedNodes.ReadBytes(address - length + 1, buf, 0, length);
            return buf;
        }

        /// <summary>
        /// Get the node address from the provided hash slot
        /// </summary>
        /// <param name = "hashSlot">the hash slot to read</param>
        /// <returns>the node address</returns>
        public virtual long GetNodeAddress(long hashSlot)
        {
            return fstNodeAddress[hashSlot];
        }

        /// <summary>
        /// Set the node address from the provided hash slot
        /// </summary>
        /// <param name = "hashSlot">the hash slot to write to</param>
        /// <param name = "nodeAddress">the node address</param>
        public virtual void SetNodeAddress(long hashSlot, long nodeAddress)
        {
            if (!(fstNodeAddress[hashSlot] == 0))
                Debug.Fail("fstNodeAddress[hashSlot]==0");
            fstNodeAddress[hashSlot] = nodeAddress;
            count++;
        }

        /// <summary>
        /// copy the node bytes from the FST
        /// </summary>
        internal virtual void CopyNodeBytes(long hashSlot, byte[] bytes, int length)
        {
            if (!(copiedNodeAddress[hashSlot] == 0))
                Debug.Fail("copiedNodeAddress[hashSlot]==0");
            copiedNodes.Append(bytes, 0, length);
            // this node in reverse
            copiedNodeAddress[hashSlot] = copiedNodes.GetPosition() - 1;
        }

        /// <summary>
        /// promote the node bytes from the fallback table
        /// </summary>
        internal virtual void CopyFallbackNodeBytes(long hashSlot, PagedGrowableHash fallbackTable, long fallbackHashSlot, int nodeLength)
        {
            if (!(copiedNodeAddress[hashSlot] == 0))
                Debug.Fail("copiedNodeAddress[hashSlot]==0");
            long fallbackAddress = fallbackTable.copiedNodeAddress[fallbackHashSlot];
            // start address
            long fallbackStartAddress = fallbackAddress - nodeLength + 1;
            if (!(fallbackStartAddress >= 0))
                Debug.Fail("fallbackStartAddress>=0");
            copiedNodes.Append(fallbackTable.copiedNodes, fallbackStartAddress, nodeLength);
            // this node in reverse
            copiedNodeAddress[hashSlot] = copiedNodes.GetPosition() - 1;
        }

        private void Rehash(long lastNodeAddress)
        {
            // double hash table size on each rehash
            long newSize = 2 * fstNodeAddress.Count();
            PagedGrowableWriter newCopiedNodeAddress = new PagedGrowableWriter(newSize, BLOCK_SIZE_BYTES, PackedInts.BitsRequired(copiedNodes.GetPosition()), PackedInts.COMPACT);
            PagedGrowableWriter newFSTNodeAddress = new PagedGrowableWriter(newSize, BLOCK_SIZE_BYTES, PackedInts.BitsRequired(lastNodeAddress), PackedInts.COMPACT);
            long newMask = newFSTNodeAddress.Count() - 1;
            for (long idx = 0; idx < fstNodeAddress.Count(); idx++)
            {
                long address = fstNodeAddress[idx];
                if (address != 0)
                {
                    long hashSlot = Hash(address, idx) & newMask;
                    int c = 0;
                    while (true)
                    {
                        if (newFSTNodeAddress[hashSlot] == 0)
                        {
                            newFSTNodeAddress[hashSlot] = address;
                            newCopiedNodeAddress[hashSlot] = copiedNodeAddress[idx];
                            break;
                        }

                        // quadratic probe
                        hashSlot = (hashSlot + (++c)) & newMask;
                    }
                }
            }

            mask = newMask;
            fstNodeAddress = newFSTNodeAddress;
            copiedNodeAddress = newCopiedNodeAddress;
        }

        // node!
        private long Hash(long nodeAddress, long hashSlot)
        {
            FST.BytesReader @in = GetBytesReader(nodeAddress, hashSlot);
            int PRIME = 31;
            long h = 0;
            this.pclass.fstCompiler.fst.ReadFirstRealTargetArc(nodeAddress, this.pclass.scratchArc, @in);
            while (true)
            {
                h = PRIME * h + this.pclass.scratchArc.Label();
                h = PRIME * h + (int)((this.pclass.scratchArc.Target() ^ (this.pclass.scratchArc.Target() >> 32)));
                h = PRIME * h + this.pclass.scratchArc.Output().GetHashCode();
                h = PRIME * h + this.pclass.scratchArc.NextFinalOutput().GetHashCode();
                if (this.pclass.scratchArc.IsFinal())
                {
                    h += 17;
                }

                if (this.pclass.scratchArc.IsLast())
                {
                    break;
                }

                this.pclass.fstCompiler.fst.ReadNextRealArc(this.pclass.scratchArc, @in);
            }

            return h;
        }

        /// <summary>
        /// Compares an unfrozen node (UnCompiledNode) with a frozen node at byte location address
        /// (long), returning the node length if the two nodes are equals, or -1 otherwise
        /// 
        /// <p>The node length will be used to promote the node from the fallback table to the primary
        /// table
        /// </summary>
        private int NodesEqual(FSTCompiler.UnCompiledNode<T> node, long address, long hashSlot)
        {
            FST.BytesReader @in = GetBytesReader(address, hashSlot);
            this.pclass.fstCompiler.fst.ReadFirstRealTargetArc(address, this.pclass.scratchArc, @in);
            // fail fast for a node with fixed length arcs
            if (this.pclass.scratchArc.BytesPerArc() != 0)
            {
                if (!(node.numArcs > 0))
                    Debug.Fail("node.numArcs>0");
                // sparse or dense
                switch (this.pclass.scratchArc.NodeFlags())
                {
                    case FST.ARCS_FOR_BINARY_SEARCH:
                        // sparse
                        if (node.numArcs != this.pclass.scratchArc.NumArcs())
                        {
                            return -1;
                        }

                        break;
                    case FST.ARCS_FOR_DIRECT_ADDRESSING:
                        // not actually be arcs), and the number of arcs
                        if ((node.arcs[node.numArcs - 1].label - node.arcs[0].label + 1) != this.pclass.scratchArc.NumArcs() || node.numArcs != FST.Arc.BitTable.CountBits(this.pclass.scratchArc, @in))
                        {
                            return -1;
                        }

                        break;
                    case FST.ARCS_FOR_CONTINUOUS:
                        if ((node.arcs[node.numArcs - 1].label - node.arcs[0].label + 1) != this.pclass.scratchArc.NumArcs())
                        {
                            return -1;
                        }

                        break;
                    default:
                        throw new InvalidOperationException("unhandled scratchArc.nodeFlag() " + this.pclass.scratchArc.NodeFlags());
                        break;
                }
            }

            // compare arc by arc to see if there is a difference
            for (int arcUpto = 0; arcUpto < node.numArcs; arcUpto++)
            {
                FSTCompiler.Arc<T> arc = node.arcs[arcUpto];
                if (arc.label != this.pclass.scratchArc.Label() || arc.output.Equals(this.pclass.scratchArc.Output()) == false || ((FSTCompiler.CompiledNode)(arc.target)).node != this.pclass.scratchArc.Target() || arc.nextFinalOutput.Equals(this.pclass.scratchArc.NextFinalOutput()) == false || arc.isFinal != this.pclass.scratchArc.IsFinal())
                {
                    return -1;
                }

                if (this.pclass.scratchArc.IsLast())
                {
                    if (arcUpto == node.numArcs - 1)
                    {
                        // position is 1 index past the starting address, as we are reading in backward
                        return Math.ToIntExact(address - @in.GetPosition());
                    }
                    else
                    {
                        return -1;
                    }
                }

                this.pclass.fstCompiler.fst.ReadNextRealArc(this.pclass.scratchArc, @in);
            }

            return -1;
        }

        private FST.BytesReader GetBytesReader(long nodeAddress, long hashSlot)
        {
            // make sure the nodeAddress and hashSlot is consistent
            if (!(fstNodeAddress[hashSlot] == nodeAddress))
                Debug.Fail("fstNodeAddress[hashSlot]==nodeAddress");
            long localAddress = copiedNodeAddress[hashSlot];
            bytesReader.SetPosDelta(nodeAddress - localAddress);
            return bytesReader;
        }

        private readonly NodeHash pclass;
    }
}
