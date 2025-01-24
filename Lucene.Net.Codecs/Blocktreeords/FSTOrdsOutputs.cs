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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Blocktreeords;
internal sealed class FSTOrdsOutputs : Outputs<FSTOrdsOutputs.Output>
{
    public static readonly Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output NO_OUTPUT = new Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output(new BytesRef(), 0, 0);
    private static readonly BytesRef NO_BYTES = new BytesRef();
    /// <summary>
    /// </summary>
    /// <param name = "startOrd">Inclusive:</param>
    /// <param name = "endOrd">Inclusive:</param>
    public record Output(BytesRef bytes, long startOrd, long endOrd)
    {
        public Output()
        {
            if (!(startOrd >= 0))
                throw new InvalidOperationException("startOrd=" + startOrd);
            if (!(endOrd >= 0))
                throw new InvalidOperationException("endOrd=" + endOrd);
        }

        public override string ToString()
        {
            long x;
            if (endOrd > long.MaxValue / 2)
            {
                x = long.MaxValue - endOrd;
            }
            else
            {
                if (!(endOrd >= 0))
                    throw new InvalidOperationException();
                x = -endOrd;
            }

            return startOrd + " to " + x;
        }
    }

    public override Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output Common(Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output1, Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output2)
    {
        BytesRef bytes1 = output1.bytes;
        BytesRef bytes2 = output2.bytes;
        if (!(bytes1 != null))
            throw new InvalidOperationException();
        if (!(bytes2 != null))
            throw new InvalidOperationException();
        int pos1 = bytes1.offset;
        int pos2 = bytes2.offset;
        int stopAt1 = pos1 + Math.Min(bytes1.length, bytes2.length);
        while (pos1 < stopAt1)
        {
            if (bytes1.bytes[pos1] != bytes2.bytes[pos2])
            {
                break;
            }

            pos1++;
            pos2++;
        }

        BytesRef prefixBytes;
        if (pos1 == bytes1.offset)
        {
            // no common prefix
            prefixBytes = NO_BYTES;
        }
        else if (pos1 == bytes1.offset + bytes1.length)
        {
            // bytes1 is a prefix of bytes2
            prefixBytes = bytes1;
        }
        else if (pos2 == bytes2.offset + bytes2.length)
        {
            // bytes2 is a prefix of bytes1
            prefixBytes = bytes2;
        }
        else
        {
            prefixBytes = new BytesRef(bytes1.bytes, bytes1.offset, pos1 - bytes1.offset);
        }

        return NewOutput(prefixBytes, Math.Min(output1.startOrd, output2.startOrd), Math.Min(output1.endOrd, output2.endOrd));
    }

    public override Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output Subtract(Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output, Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output inc)
    {
        if (!(output != null))
            throw new InvalidOperationException();
        if (!(inc != null))
            throw new InvalidOperationException();
        if (inc == NO_OUTPUT)
        {
            // no prefix removed
            return output;
        }
        else
        {
            if (!(StringHelper.StartsWith(output.bytes, inc.bytes)))
                throw new InvalidOperationException();
            BytesRef suffix;
            if (inc.bytes.length == output.bytes.length)
            {
                // entire output removed
                suffix = NO_BYTES;
            }
            else if (inc.bytes.length == 0)
            {
                suffix = output.bytes;
            }
            else
            {
                if (!(inc.bytes.length < output.bytes.length))
                    throw new InvalidOperationException("inc.length=" + inc.bytes.length + " vs output.length=" + output.bytes.length);
                if (!(inc.bytes.length > 0))
                    throw new InvalidOperationException();
                suffix = new BytesRef(output.bytes.bytes, output.bytes.offset + inc.bytes.length, output.bytes.length - inc.bytes.length);
            }

            if (!(output.startOrd >= inc.startOrd))
                throw new InvalidOperationException();
            if (!(output.endOrd >= inc.endOrd))
                throw new InvalidOperationException();
            return NewOutput(suffix, output.startOrd - inc.startOrd, output.endOrd - inc.endOrd);
        }
    }

    public override Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output Add(Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output prefix, Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output)
    {
        if (!(prefix != null))
            throw new InvalidOperationException();
        if (!(output != null))
            throw new InvalidOperationException();
        if (prefix == NO_OUTPUT)
        {
            return output;
        }
        else if (output == NO_OUTPUT)
        {
            return prefix;
        }
        else
        {
            BytesRef bytes = new BytesRef(prefix.bytes.length + output.bytes.length);
            Array.Copy(prefix.bytes.bytes, prefix.bytes.offset, bytes.bytes, 0, prefix.bytes.length);
            Array.Copy(output.bytes.bytes, output.bytes.offset, bytes.bytes, prefix.bytes.length, output.bytes.length);
            bytes.length = prefix.bytes.length + output.bytes.length;
            return NewOutput(bytes, prefix.startOrd + output.startOrd, prefix.endOrd + output.endOrd);
        }
    }

    public override void Write(Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output prefix, Org.Apache.Lucene.Store.DataOutput @out)
    {
        @out.WriteVInt(prefix.bytes.length);
        @out.WriteBytes(prefix.bytes.bytes, prefix.bytes.offset, prefix.bytes.length);
        @out.WriteVLong(prefix.startOrd);
        @out.WriteVLong(prefix.endOrd);
    }

    public override Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output Read(Org.Apache.Lucene.Store.DataInput @in)
    {
        int len = @in.ReadVInt();
        BytesRef bytes;
        if (len == 0)
        {
            bytes = NO_BYTES;
        }
        else
        {
            bytes = new BytesRef(len);
            @in.ReadBytes(bytes.bytes, 0, len);
            bytes.length = len;
        }

        long startOrd = @in.ReadVLong();
        long endOrd = @in.ReadVLong();
        Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output result = NewOutput(bytes, startOrd, endOrd);
        return result;
    }

    public override void SkipOutput(Org.Apache.Lucene.Store.DataInput @in)
    {
        int len = @in.ReadVInt();
        @in.SkipBytes(len);
        @in.ReadVLong();
        @in.ReadVLong();
    }

    public override void SkipFinalOutput(Org.Apache.Lucene.Store.DataInput @in)
    {
        SkipOutput(@in);
    }

    public override Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output GetNoOutput()
    {
        return NO_OUTPUT;
    }

    public override string OutputToString(Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output)
    {
        if ((output.endOrd == 0 || output.endOrd == long.MaxValue) && output.startOrd == 0)
        {
            return "";
        }
        else
        {
            return output.ToString();
        }
    }

    public Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output NewOutput(BytesRef bytes, long startOrd, long endOrd)
    {
        if (bytes.length == 0 && startOrd == 0 && endOrd == 0)
        {
            return NO_OUTPUT;
        }
        else
        {
            return new Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output(bytes, startOrd, endOrd);
        }
    }

    public override long RamBytesUsed(Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output)
    {
        return 2 * RamUsageEstimator.NUM_BYTES_OBJECT_HEADER + 2 * sizeof(long)  + 2 * RamUsageEstimator.NUM_BYTES_OBJECT_REF + RamUsageEstimator.NUM_BYTES_ARRAY_HEADER + 2 * sizeof(int) + output.bytes.length;
    }
}