using Lucene.Util.Packed;

namespace Lucene.Util.Fst;

/// <summary>
/// <para>
/// This is essentially a LRU cache to maintain and lookup node suffix. Un-compiled node can be added
/// into the cache and if a similar node exists we will return its address in the FST. A node is
/// defined as similar if it has the same label, arcs, outputs &amp; other properties that identify a
/// node.
/// </para>
/// <para>
/// The total size of the cache is controlled through the constructor parameter <c>ramLimitMB</c> Implementation-wise, we maintain two lookup tables, a primary table where node can be
/// looked up from, and a fallback lookup table in case the lookup in the primary table fails. Nodes
/// from the fallback table can also be promoted to the primary table when that happens. When the
/// primary table is full, we swap it with the fallback table and clear out the primary table.
/// </para>
/// <para>
/// To lookup the node address, we build a special hash table which maps from the Node hash value
/// to the Node address in the FST, called <c>PagedGrowableHash</c>. Internally it uses <see cref="PagedGrowableWriter"/> to store the mapping, which allows efficient packing the hash &amp; address long
/// values, and uses <see cref="Lucene.Util.ByteBlockPool"/> to store the actual node content (arcs &amp; outputs).
/// </para>
/// </summary>
internal sealed class FSTSuffixNodeCache<T> : IAccountable
    where T : class
{
    private static readonly long BASE_RAM_BYTES = RamUsageEstimator.ShallowSizeOfInstance(typeof(FSTSuffixNodeCache<T>));

    // primary table -- we add nodes into this until it reaches the requested tableSizeLimit/2, then
    // we move it to fallback
    private PagedGrowableHash primaryTable;
    // how many nodes are allowed to store in both primary and fallback tables; when primary gets full
    // (tableSizeLimit/2), we move it to the
    // fallback table
    private readonly long ramLimitBytes;
    // fallback table.  if we fallback and find the frozen node here, we promote it to primary table,
    // for a simplistic and lowish-RAM-overhead
    // (compared to e.g. LinkedHashMap) LRU behaviour.  fallbackTable is read-only.
    private PagedGrowableHash fallbackTable;
    private readonly FSTCompiler<T> fstCompiler;
    private readonly FST.Arc<T> scratchArc = new FST.Arc<T>();
    // store the last fallback table node length in getFallback()
    private int lastFallbackNodeLength;
    // store the last fallback table hashtable slot in getFallback()
    private long lastFallbackHashSlot;
    /// <summary>
    /// ramLimitMB is the max RAM we can use for recording suffixes. If we hit this limit, the least
    /// recently used suffixes are discarded, and the FST is no longer minimalI. Still, larger
    /// ramLimitMB will make the FST smaller (closer to minimal).
    /// </summary>
    public FSTSuffixNodeCache(FSTCompiler<T> fstCompiler, double ramLimitMB)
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
            ramLimitBytes = (long)asBytes;
        }

        primaryTable = new PagedGrowableHash(this);
        this.fstCompiler = fstCompiler;
    }

    private long GetFallback(FSTCompiler<T>.UnCompiledNode<T> nodeIn, long hash)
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

    public long Add(FSTCompiler<T>.UnCompiledNode<T> nodeIn)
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
                    if (Asserts.Enabled && !(lastFallbackHashSlot != -1 && lastFallbackNodeLength != -1))
                        throw new InvalidOperationException("lastFallbackHashSlot!=-1&&lastFallbackNodeLength!=-1");
                    // it was already in fallback -- promote to primary
                    primaryTable.SetNodeAddress(hashSlot, nodeAddress);
                    primaryTable.CopyFallbackNodeBytes(hashSlot, fallbackTable, lastFallbackHashSlot, lastFallbackNodeLength);
                }
                else
                {
                    // not in fallback either -- freeze & add the incoming node
                    // freeze & add
                    nodeAddress = fstCompiler.AddNode(nodeIn);
                    // we use 0 as empty marker in hash table, so it better be impossible to get a frozen node
                    // at 0:
                    if (Asserts.Enabled && !(nodeAddress != FST.FINAL_END_NODE && nodeAddress != FST.NON_FINAL_END_NODE))
                        throw new InvalidOperationException("nodeAddress!=FST.FINAL_END_NODE&&nodeAddress!=FST.NON_FINAL_END_NODE");
                    primaryTable.SetNodeAddress(hashSlot, nodeAddress);
                    primaryTable.CopyNodeBytes(hashSlot, fstCompiler.scratchBytes.GetBytes(), fstCompiler.scratchBytes.GetPosition());
                    // confirm frozen hash and unfrozen hash are the same
                    if (Asserts.Enabled && !(primaryTable.Hash(nodeAddress, hashSlot) == hash))
                        throw new InvalidOperationException("mismatch frozenHash=" + primaryTable.Hash(nodeAddress, hashSlot) + " vs hash=" + hash);
                }

                // how many bytes would be used if we had "perfect" hashing:
                //  - x2 for fstNodeAddress for FST node address
                //  - x2 for copiedNodeAddress for copied node address
                //  - the bytes copied out FST to the hashtable copiedNodes
                // each account for approximate hash table overhead halfway between 33.3% and 66.6%
                // note that some of the copiedNodes are shared between fallback and primary tables so this
                // computation is pessimistic
                long copiedBytes = primaryTable.copiedNodes.GetPosition();
                long ramBytesUsed = primaryTable.count * 2 * PackedInts.BitsRequired(nodeAddress) / 8 + primaryTable.count * 2 * PackedInts.BitsRequired(copiedBytes) / 8 + copiedBytes;
                // NOTE: we could instead use the more precise RAM used, but this leads to unpredictable
                // quantized behavior due to 2X rehashing where for large ranges of the RAM limit, the
                // size of the FST does not change, and then suddenly when you cross a secret threshold,
                // it drops.  With this approach (measuring "perfect" hash storage and approximating the
                // overhead), the behaviour is more strictly monotonic: larger RAM limits smoothly result
                // in smaller FSTs, even if the precise RAM used is not always under the limit.
                // divide limit by 2 because fallback gets half the RAM and primary gets the other half
                if (ramBytesUsed >= ramLimitBytes / 2)
                {
                    // time to fallback -- fallback is now used read-only to promote a node (suffix) to
                    // primary if we encounter it again
                    fallbackTable = primaryTable;
                    // size primary table the same size to reduce rehash cost
                    // TODO: we could clear & reuse the previous fallbackTable, instead of allocating a new
                    //       to reduce GC load
                    primaryTable = new PagedGrowableHash(nodeAddress, Math.Max(16, primaryTable.fstNodeAddress.Size()), this);
                }
                else if (primaryTable.count > primaryTable.fstNodeAddress.Size() * (2F / 3))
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

    // hash code for an unfrozen node.  This must be identical
    // to the frozen case (below)!!
    private long Hash(FSTCompiler<T>.UnCompiledNode<T> node)
    {
        int PRIME = 31;
        long h = 0;
        // TODO: maybe if number of arcs is high we can safely subsample?
        for (int arcIdx = 0; arcIdx < node.numArcs; arcIdx++)
        {
            FSTCompiler<T>.Arc<T> arc = node.arcs[arcIdx];
            h = PRIME * h + arc.label;
            long n = ((FSTCompiler<T>.CompiledNode)arc.target).node;
            h = PRIME * h + (int)(n ^ (n >> 32));
            h = PRIME * h + arc.output.GetHashCode();
            h = PRIME * h + arc.nextFinalOutput.GetHashCode();
            if (arc.isFinal)
            {
                h += 17;
            }
        }

        return h;
    }

    public long RamBytesUsed()
    {
        long ramBytesUsed = BASE_RAM_BYTES + primaryTable.RamBytesUsed();
        if (fallbackTable != null)
        {
            ramBytesUsed += fallbackTable.RamBytesUsed();
        }

        return ramBytesUsed;
    }

    /// <summary>
    /// Inner class because it needs access to hash function and FST bytes.
    /// </summary>
    internal class PagedGrowableHash : IAccountable
    {
        // storing the FST node address where the position is the masked hash of the node arcs
        internal PagedGrowableWriter fstNodeAddress;
        // storing the local copiedNodes address in the same position as fstNodeAddress
        // here we are effectively storing a Map<Long, Long> from the FST node address to copiedNodes
        // address
        private PagedGrowableWriter copiedNodeAddress;
        internal long count;
        internal long mask;

        // storing the byte slice from the FST for nodes we added to the hash so that we don't need to
        // look up from the FST itself, so the FST bytes can stream directly to disk as append-only
        // writes.
        // each node will be written subsequently
        internal readonly ByteBlockPool copiedNodes;
        // the {@link FST.BytesReader} to read from copiedNodes. we use this when computing a frozen
        // node hash
        // or comparing if a frozen and unfrozen nodes are equal
        private readonly ByteBlockPoolReverseBytesReader bytesReader;
        // 256K blocks, but note that the final block is sized only as needed so it won't use the full
        // block size when just a few elements were written to it
        private static readonly int BLOCK_SIZE_BYTES = 1 << 18;
        public PagedGrowableHash(FSTSuffixNodeCache<T> pclass)
        {
            this.pclass = pclass;
            fstNodeAddress = new PagedGrowableWriter(16, BLOCK_SIZE_BYTES, 8, PackedInts.COMPACT);
            copiedNodeAddress = new PagedGrowableWriter(16, BLOCK_SIZE_BYTES, 8, PackedInts.COMPACT);
            mask = 15;
            copiedNodes = new ByteBlockPool(new ByteBlockPool.DirectAllocator());
            bytesReader = new ByteBlockPoolReverseBytesReader(copiedNodes);
        }

        public PagedGrowableHash(long lastNodeAddress, long size, FSTSuffixNodeCache<T> pclass)
        {
            this.pclass = pclass;
            fstNodeAddress = new PagedGrowableWriter(size, BLOCK_SIZE_BYTES, PackedInts.BitsRequired(lastNodeAddress), PackedInts.COMPACT);
            copiedNodeAddress = new PagedGrowableWriter(size, BLOCK_SIZE_BYTES, 8, PackedInts.COMPACT);
            mask = size - 1;
            if (Asserts.Enabled && !((mask & size) == 0))
                throw new InvalidOperationException("size must be a power-of-2; got size=" + size + " mask=" + mask);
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
            if (Asserts.Enabled && !(address - length + 1 >= 0))
                throw new InvalidOperationException("address-length+1>=0");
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
            if (Asserts.Enabled && !(fstNodeAddress[hashSlot] == 0))
                throw new InvalidOperationException("fstNodeAddress[hashSlot]==0");
            fstNodeAddress[hashSlot] = nodeAddress;
            count++;
        }

        /// <summary>
        /// copy the node bytes from the FST
        /// </summary>
        internal virtual void CopyNodeBytes(long hashSlot, byte[] bytes, int length)
        {
            if (Asserts.Enabled && !(copiedNodeAddress[hashSlot] == 0))
                throw new InvalidOperationException("copiedNodeAddress[hashSlot]==0");
            copiedNodes.Append(bytes, 0, length);
            // write the offset, which points to the last byte of the node we copied since we later read
            // this node in reverse
            copiedNodeAddress[hashSlot] = copiedNodes.GetPosition() - 1;
        }

        /// <summary>
        /// promote the node bytes from the fallback table
        /// </summary>
        internal virtual void CopyFallbackNodeBytes(long hashSlot, PagedGrowableHash fallbackTable, long fallbackHashSlot, int nodeLength)
        {
            if (Asserts.Enabled && !(copiedNodeAddress[hashSlot] == 0))
                throw new InvalidOperationException("copiedNodeAddress[hashSlot]==0");
            long fallbackAddress = fallbackTable.copiedNodeAddress[fallbackHashSlot];
            // fallbackAddress is the last offset of the node, but we need to copy the bytes from the
            // start address
            long fallbackStartAddress = fallbackAddress - nodeLength + 1;
            if (Asserts.Enabled && !(fallbackStartAddress >= 0))
                throw new InvalidOperationException("fallbackStartAddress>=0");
            copiedNodes.Append(fallbackTable.copiedNodes, fallbackStartAddress, nodeLength);
            // write the offset, which points to the last byte of the node we copied since we later read
            // this node in reverse
            copiedNodeAddress[hashSlot] = copiedNodes.GetPosition() - 1;
        }

        internal void Rehash(long lastNodeAddress)
        {
            // TODO: https://github.com/apache/lucene/issues/12744
            // should we always use a small startBitsPerValue here (e.g 8) instead base off of
            // lastNodeAddress?
            // double hash table size on each rehash
            long newSize = 2 * fstNodeAddress.Size();
            PagedGrowableWriter newCopiedNodeAddress = new PagedGrowableWriter(newSize, BLOCK_SIZE_BYTES, PackedInts.BitsRequired(copiedNodes.GetPosition()), PackedInts.COMPACT);
            PagedGrowableWriter newFSTNodeAddress = new PagedGrowableWriter(newSize, BLOCK_SIZE_BYTES, PackedInts.BitsRequired(lastNodeAddress), PackedInts.COMPACT);
            long newMask = newFSTNodeAddress.Size() - 1;
            for (long idx = 0; idx < fstNodeAddress.Size(); idx++)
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

        // hash code for a frozen node.  this must precisely match the hash computation of an unfrozen
        // node!
        internal long Hash(long nodeAddress, long hashSlot)
        {
            FST.BytesReader @in = GetBytesReader(nodeAddress, hashSlot);
            int PRIME = 31;
            long h = 0;
            this.pclass.fstCompiler.fst.ReadFirstRealTargetArc(nodeAddress, this.pclass.scratchArc, @in);
            while (true)
            {
                h = PRIME * h + this.pclass.scratchArc.Label();
                h = PRIME * h + (int)(this.pclass.scratchArc.Target() ^ (this.pclass.scratchArc.Target() >> 32));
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
        /// <para>
        /// Compares an unfrozen node (UnCompiledNode) with a frozen node at byte location address
        /// (long), returning the node length if the two nodes are equals, or -1 otherwise
        /// </para>
        /// <para>
        /// The node length will be used to promote the node from the fallback table to the primary
        /// table
        /// </para>
        /// </summary>
        internal int NodesEqual(FSTCompiler<T>.UnCompiledNode<T> node, long address, long hashSlot)
        {
            FST.BytesReader @in = GetBytesReader(address, hashSlot);
            this.pclass.fstCompiler.fst.ReadFirstRealTargetArc(address, this.pclass.scratchArc, @in);
            // fail fast for a node with fixed length arcs
            if (this.pclass.scratchArc.BytesPerArc() != 0)
            {
                if (Asserts.Enabled && !(node.numArcs > 0))
                    throw new InvalidOperationException("node.numArcs>0");
                // the frozen node uses fixed-with arc encoding (same number of bytes per arc), but may be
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
                        // dense -- compare both the number of labels allocated in the array (some of which may
                        // not actually be arcs), and the number of arcs
                        if ((node.arcs[node.numArcs - 1].label - node.arcs[0].label + 1) != this.pclass.scratchArc.NumArcs() || node.numArcs != FST.Arc<T>.BitTable.CountBits(this.pclass.scratchArc, @in))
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
                }
            }

            // compare arc by arc to see if there is a difference
            for (int arcUpto = 0; arcUpto < node.numArcs; arcUpto++)
            {
                FSTCompiler<T>.Arc<T> arc = node.arcs[arcUpto];
                if (arc.label != this.pclass.scratchArc.Label() || arc.output.Equals(this.pclass.scratchArc.Output()) == false || ((FSTCompiler<T>.CompiledNode)arc.target).node != this.pclass.scratchArc.Target() || arc.nextFinalOutput.Equals(this.pclass.scratchArc.NextFinalOutput()) == false || arc.isFinal != this.pclass.scratchArc.IsFinal())
                {
                    return -1;
                }

                if (this.pclass.scratchArc.IsLast())
                {
                    if (arcUpto == node.numArcs - 1)
                    {
                        // position is 1 index past the starting address, as we are reading in backward
                        return checked((int)(address - @in.GetPosition()));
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
            if (Asserts.Enabled && !(fstNodeAddress[hashSlot] == nodeAddress))
                throw new InvalidOperationException("fstNodeAddress[hashSlot]==nodeAddress");
            long localAddress = copiedNodeAddress[hashSlot];
            bytesReader.SetPosDelta(nodeAddress - localAddress);
            return bytesReader;
        }

        public virtual long RamBytesUsed()
        {
            return copiedNodes.RamBytesUsed() + fstNodeAddress.RamBytesUsed() + copiedNodeAddress.RamBytesUsed();
        }

        private readonly FSTSuffixNodeCache<T> pclass;
    }
}
