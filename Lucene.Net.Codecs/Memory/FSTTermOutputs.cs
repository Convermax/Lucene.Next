using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Fst;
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

namespace Org.Apache.Lucene.Codecs.Memory;
internal class FSTTermOutputs : Outputs<FSTTermOutputs.TermData>
{
    private static readonly TermData NO_OUTPUT = new TermData();
    // private static boolean TEST = false;
    private readonly bool hasPos;
    /// <summary>
    /// Represents the metadata for one term. On an FST, only long[] part is 'shared' and pushed
    /// towards root. byte[] and term stats will be kept on deeper arcs.
    /// </summary>
    internal class TermData : Accountable
    {
        private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(TermData));
        internal byte[] bytes;
        internal int docFreq;
        internal long totalTermFreq;
        internal TermData()
        {
            this.bytes = null;
            this.docFreq = 0;
            this.totalTermFreq = -1;
        }

        internal TermData(byte[] bytes, int docFreq, long totalTermFreq)
        {
            this.bytes = bytes;
            this.docFreq = docFreq;
            this.totalTermFreq = totalTermFreq;
        }

        public virtual long RamBytesUsed()
        {
            long ramBytesUsed = BASE_RAM_BYTES_USED;
            if (bytes != null)
            {
                ramBytesUsed += RamUsageEstimator.SizeOf(bytes);
            }

            return ramBytesUsed;
        }

        // NOTE: actually, FST nodes are seldom
        // identical when outputs on their arcs
        // aren't NO_OUTPUTs.
        public override int GetHashCode()
        {
            int hash = 0;
            if (bytes != null)
            {
                int end = bytes.Length;
                for (int i = 0; i < end; i++)
                {
                    hash += bytes[i];
                }
            }

            hash += docFreq + totalTermFreq;
            return hash;
        }

        public override string ToString()
        {
            return "FSTTermOutputs$TermData bytes=" + DummyArrays.ToString(bytes) + " docFreq=" + docFreq + " totalTermFreq=" + totalTermFreq;
        }

        public override bool Equals(object other_)
        {
            if (other_ == this)
            {
                return true;
            }
            else if (!(other_ is FSTTermOutputs.TermData))
            {
                return false;
            }

            TermData other = (TermData)(other_);
            return StatsEqual(this, other) && BytesEqual(this, other);
        }
    }

    protected FSTTermOutputs(FieldInfo fieldInfo)
    {
        this.hasPos = fieldInfo.GetIndexOptions() != IndexOptions.DOCS;
    }

    public override long RamBytesUsed(TermData output)
    {
        return output.RamBytesUsed();
    }

    public override TermData Common(TermData t1, TermData t2)
    {
        // if (TEST) System.out.print("common("+t1+", "+t2+") = ");
        if (t1 == NO_OUTPUT || t2 == NO_OUTPUT)
        {
            // if (TEST) System.out.println("ret:"+NO_OUTPUT);
            return NO_OUTPUT;
        }

        TermData ret;
        if (StatsEqual(t1, t2) && BytesEqual(t1, t2))
        {
            ret = t1;
        }
        else
        {
            ret = NO_OUTPUT;
        }

        // if (TEST) System.out.println("ret:"+ret);
        return ret;
    }

    public override TermData Subtract(TermData t1, TermData t2)
    {
        // if (TEST) System.out.print("subtract("+t1+", "+t2+") = ");
        if (t2 == NO_OUTPUT)
        {
            // if (TEST) System.out.println("ret:"+t1);
            return t1;
        }

        TermData ret;
        if (StatsEqual(t1, t2) && BytesEqual(t1, t2))
        {
            ret = NO_OUTPUT;
        }
        else
        {
            ret = new TermData(t1.bytes, t1.docFreq, t1.totalTermFreq);
        }

        // if (TEST) System.out.println("ret:"+ret);
        return ret;
    }

    // TODO: if we refactor a 'addSelf(TermData other)',
    // we can gain about 5~7% for fuzzy queries, however this also
    // means we are putting too much stress on FST Outputs decoding?
    public override TermData Add(TermData t1, TermData t2)
    {
        // if (TEST) System.out.print("add("+t1+", "+t2+") = ");
        if (t1 == NO_OUTPUT)
        {
            // if (TEST) System.out.println("ret:"+t2);
            return t2;
        }
        else if (t2 == NO_OUTPUT)
        {
            // if (TEST) System.out.println("ret:"+t1);
            return t1;
        }

        TermData ret;
        if (t2.bytes != null || t2.docFreq > 0)
        {
            ret = new TermData(t2.bytes, t2.docFreq, t2.totalTermFreq);
        }
        else
        {
            ret = new TermData(t1.bytes, t1.docFreq, t1.totalTermFreq);
        }

        // if (TEST) System.out.println("ret:"+ret);
        return ret;
    }

    public override void Write(TermData data, Org.Apache.Lucene.Store.DataOutput @out)
    {
        if (!(hasPos || data.totalTermFreq == -1))
            Debug.Fail("hasPos||data.totalTermFreq==-1");
        int bit0 = ((data.bytes == null || data.bytes.Length == 0) ? 0 : 1);
        int bit1 = ((data.docFreq == 0) ? 0 : 1) << 1;
        int bits = bit0 | bit1;
        if (bit0 > 0)
        {
            // determine extra length
            if (data.bytes.Length < 32)
            {
                bits |= (data.bytes.Length << 2);
                @out.WriteByte((byte)(bits));
            }
            else
            {
                @out.WriteByte((byte)(bits));
                @out.WriteVInt(data.bytes.Length);
            }
        }
        else
        {
            @out.WriteByte((byte)(bits));
        }

        if (bit0 > 0)
        {
            // bytes exists
            @out.WriteBytes(data.bytes, 0, data.bytes.Length);
        }

        if (bit1 > 0)
        {
            // stats exist
            if (hasPos)
            {
                if (data.docFreq == data.totalTermFreq)
                {
                    @out.WriteVInt((data.docFreq << 1) | 1);
                }
                else
                {
                    @out.WriteVInt((data.docFreq << 1));
                    @out.WriteVLong(data.totalTermFreq - data.docFreq);
                }
            }
            else
            {
                @out.WriteVInt(data.docFreq);
            }
        }
    }

    public override TermData Read(Org.Apache.Lucene.Store.DataInput @in)
    {
        byte[] bytes = null;
        int docFreq = 0;
        long totalTermFreq = -1;
        int bits = @in.ReadByte() & 0xff;
        int bit0 = bits & 1;
        int bit1 = bits & 2;
        int bytesSize = (bits >>> 2);
        if (bit0 > 0 && bytesSize == 0)
        {
            // determine extra length
            bytesSize = @in.ReadVInt();
        }

        if (bit0 > 0)
        {
            // bytes exists
            bytes = new byte[bytesSize];
            @in.ReadBytes(bytes, 0, bytesSize);
        }

        if (bit1 > 0)
        {
            // stats exist
            int code = @in.ReadVInt();
            if (hasPos)
            {
                totalTermFreq = docFreq = code >>> 1;
                if ((code & 1) == 0)
                {
                    totalTermFreq += @in.ReadVLong();
                }
            }
            else
            {
                docFreq = code;
            }
        }

        return new TermData(bytes, docFreq, totalTermFreq);
    }

    public override void SkipOutput(Org.Apache.Lucene.Store.DataInput @in)
    {
        int bits = @in.ReadByte() & 0xff;
        int bit0 = bits & 1;
        int bit1 = bits & 2;
        int bytesSize = (bits >>> 2);
        if (bit0 > 0 && bytesSize == 0)
        {
            // determine extra length
            bytesSize = @in.ReadVInt();
        }

        if (bit0 > 0)
        {
            // bytes exists
            @in.SkipBytes(bytesSize);
        }

        if (bit1 > 0)
        {
            // stats exist
            int code = @in.ReadVInt();
            if (hasPos && (code & 1) == 0)
            {
                @in.ReadVLong();
            }
        }
    }

    public override TermData GetNoOutput()
    {
        return NO_OUTPUT;
    }

    public override string OutputToString(TermData data)
    {
        return data.ToString();
    }

    internal static bool StatsEqual(TermData t1, TermData t2)
    {
        return t1.docFreq == t2.docFreq && t1.totalTermFreq == t2.totalTermFreq;
    }

    internal static bool BytesEqual(TermData t1, TermData t2)
    {
        if (t1.bytes == null && t2.bytes == null)
        {
            return true;
        }

        return t1.bytes != null && t2.bytes != null && DummyArrays.Equals(t1.bytes, t2.bytes);
    }
}