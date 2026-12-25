using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;

namespace Lucene.Codecs.BlockTreeOrds;

/// <summary>
/// A custom FST outputs implementation that stores block data (BytesRef), long ordStart, long
/// numTerms.
/// </summary>
internal sealed class FSTOrdsOutputs : Outputs<FSTOrdsOutputs.Output>
{
    public static readonly FSTOrdsOutputs.Output noOutput = new FSTOrdsOutputs.Output(new BytesRef(), 0, 0);
    private static readonly BytesRef NoBytes = new BytesRef();
    /// <summary>
    /// </summary>
    /// <param name = "StartOrd">Inclusive:</param>
    /// <param name = "EndOrd">Inclusive:</param>
    public record Output(BytesRef Bytes, long StartOrd, long EndOrd) : ValidatedRecord
    {
        protected override void Validate()
        {
            if (Asserts.Enabled && !(StartOrd >= 0))
                throw new InvalidOperationException("startOrd=" + StartOrd);
            if (Asserts.Enabled && !(EndOrd >= 0))
                throw new InvalidOperationException("endOrd=" + EndOrd);
        }

        public override string ToString()
        {
            long x;
            if (EndOrd > long.MaxValue / 2)
            {
                x = long.MaxValue - EndOrd;
            }
            else
            {
                if (Asserts.Enabled && !(EndOrd >= 0))
                    throw new InvalidOperationException("endOrd>=0");
                x = -EndOrd;
            }

            return StartOrd + " to " + x;
        }
    }

    public override FSTOrdsOutputs.Output Common(FSTOrdsOutputs.Output output1, FSTOrdsOutputs.Output output2)
    {
        BytesRef bytes1 = output1.Bytes;
        BytesRef bytes2 = output2.Bytes;
        if (Asserts.Enabled && !(bytes1 != null))
            throw new InvalidOperationException("bytes1!=null");
        if (Asserts.Enabled && !(bytes2 != null))
            throw new InvalidOperationException("bytes2!=null");
        int pos1 = bytes1.Offset;
        int pos2 = bytes2.Offset;
        int stopAt1 = pos1 + Math.Min(bytes1.Length, bytes2.Length);
        while (pos1 < stopAt1)
        {
            if (bytes1.Bytes[pos1] != bytes2.Bytes[pos2])
            {
                break;
            }

            pos1++;
            pos2++;
        }

        BytesRef prefixBytes;
        if (pos1 == bytes1.Offset)
        {
            // no common prefix
            prefixBytes = NoBytes;
        }
        else if (pos1 == bytes1.Offset + bytes1.Length)
        {
            // bytes1 is a prefix of bytes2
            prefixBytes = bytes1;
        }
        else if (pos2 == bytes2.Offset + bytes2.Length)
        {
            // bytes2 is a prefix of bytes1
            prefixBytes = bytes2;
        }
        else
        {
            prefixBytes = new BytesRef(bytes1.Bytes, bytes1.Offset, pos1 - bytes1.Offset);
        }

        return NewOutput(prefixBytes, Math.Min(output1.StartOrd, output2.StartOrd), Math.Min(output1.EndOrd, output2.EndOrd));
    }

    public override FSTOrdsOutputs.Output Subtract(FSTOrdsOutputs.Output output, FSTOrdsOutputs.Output inc)
    {
        if (Asserts.Enabled && !(output != null))
            throw new InvalidOperationException("output!=null");
        if (Asserts.Enabled && !(inc != null))
            throw new InvalidOperationException("inc!=null");
        if (inc == noOutput)
        {
            // no prefix removed
            return output;
        }
        else
        {
            if (Asserts.Enabled && !StringHelper.StartsWith(output.Bytes, inc.Bytes))
                throw new InvalidOperationException("StringHelper.StartsWith(output.bytes,inc.bytes)");
            BytesRef suffix;
            if (inc.Bytes.Length == output.Bytes.Length)
            {
                // entire output removed
                suffix = NoBytes;
            }
            else if (inc.Bytes.Length == 0)
            {
                suffix = output.Bytes;
            }
            else
            {
                if (Asserts.Enabled && !(inc.Bytes.Length < output.Bytes.Length))
                    throw new InvalidOperationException("inc.length=" + inc.Bytes.Length + " vs output.length=" + output.Bytes.Length);
                if (Asserts.Enabled && !(inc.Bytes.Length > 0))
                    throw new InvalidOperationException("inc.bytes.length>0");
                suffix = new BytesRef(output.Bytes.Bytes, output.Bytes.Offset + inc.Bytes.Length, output.Bytes.Length - inc.Bytes.Length);
            }

            if (Asserts.Enabled && !(output.StartOrd >= inc.StartOrd))
                throw new InvalidOperationException("output.startOrd>=inc.startOrd");
            if (Asserts.Enabled && !(output.EndOrd >= inc.EndOrd))
                throw new InvalidOperationException("output.endOrd>=inc.endOrd");
            return NewOutput(suffix, output.StartOrd - inc.StartOrd, output.EndOrd - inc.EndOrd);
        }
    }

    public override FSTOrdsOutputs.Output Add(FSTOrdsOutputs.Output prefix, FSTOrdsOutputs.Output output)
    {
        if (Asserts.Enabled && !(prefix != null))
            throw new InvalidOperationException("prefix!=null");
        if (Asserts.Enabled && !(output != null))
            throw new InvalidOperationException("output!=null");
        if (prefix == noOutput)
        {
            return output;
        }
        else if (output == noOutput)
        {
            return prefix;
        }
        else
        {
            BytesRef bytes = new BytesRef(prefix.Bytes.Length + output.Bytes.Length);
            Array.Copy(prefix.Bytes.Bytes, prefix.Bytes.Offset, bytes.Bytes, 0, prefix.Bytes.Length);
            Array.Copy(output.Bytes.Bytes, output.Bytes.Offset, bytes.Bytes, prefix.Bytes.Length, output.Bytes.Length);
            bytes.Length = prefix.Bytes.Length + output.Bytes.Length;
            return NewOutput(bytes, prefix.StartOrd + output.StartOrd, prefix.EndOrd + output.EndOrd);
        }
    }

    public override void Write(FSTOrdsOutputs.Output prefix, DataOutput @out)
    {
        @out.WriteVInt(prefix.Bytes.Length);
        @out.WriteBytes(prefix.Bytes.Bytes, prefix.Bytes.Offset, prefix.Bytes.Length);
        @out.WriteVLong(prefix.StartOrd);
        @out.WriteVLong(prefix.EndOrd);
    }

    public override FSTOrdsOutputs.Output Read(DataInput @in)
    {
        int len = @in.ReadVInt();
        BytesRef bytes;
        if (len == 0)
        {
            bytes = NoBytes;
        }
        else
        {
            bytes = new BytesRef(len);
            @in.ReadBytes(bytes.Bytes, 0, len);
            bytes.Length = len;
        }

        long startOrd = @in.ReadVLong();
        long endOrd = @in.ReadVLong();
        FSTOrdsOutputs.Output result = NewOutput(bytes, startOrd, endOrd);
        return result;
    }

    public override void SkipOutput(DataInput @in)
    {
        int len = @in.ReadVInt();
        @in.SkipBytes(len);
        @in.ReadVLong();
        @in.ReadVLong();
    }

    public override void SkipFinalOutput(DataInput @in)
    {
        SkipOutput(@in);
    }

    public override FSTOrdsOutputs.Output NoOutput => noOutput;

    public override string OutputToString(FSTOrdsOutputs.Output output)
    {
        if ((output.EndOrd == 0 || output.EndOrd == long.MaxValue) && output.StartOrd == 0)
        {
            return "";
        }
        else
        {
            return output.ToString();
        }
    }

    public FSTOrdsOutputs.Output NewOutput(BytesRef bytes, long startOrd, long endOrd)
    {
        if (bytes.Length == 0 && startOrd == 0 && endOrd == 0)
        {
            return noOutput;
        }
        else
        {
            return new FSTOrdsOutputs.Output(bytes, startOrd, endOrd);
        }
    }

    public override long GetRamBytesUsed(FSTOrdsOutputs.Output output)
    {
        return 2 * RamUsageEstimator.NumBytesObjectHeader + 2 * sizeof(long) + 2 * RamUsageEstimator.NumBytesObjectRef + RamUsageEstimator.NumBytesArrayHeader + 2 * sizeof(int) + output.Bytes.Length;
    }
}
