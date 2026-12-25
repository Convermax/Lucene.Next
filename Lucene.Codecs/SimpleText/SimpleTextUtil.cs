using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.SimpleText;

internal class SimpleTextUtil
{
    public static readonly byte Newline = 10;
    public static readonly byte Escape = 92;
    internal static readonly BytesRef checksum = new BytesRef("checksum ");
    public static void Write(DataOutput @out, string s, BytesRefBuilder scratch)
    {
        scratch.CopyChars(CharBuffer.Wrap(s), 0, s.Length);
        Write(@out, scratch.Get());
    }

    public static void Write(DataOutput @out, BytesRef b)
    {
        for (int i = 0; i < b.length; i++)
        {
            byte bx = b.bytes[b.offset + i];
            if (bx == Newline || bx == Escape)
            {
                @out.WriteByte(Escape);
            }

            @out.WriteByte(bx);
        }
    }

    public static void WriteNewline(DataOutput @out)
    {
        @out.WriteByte(Newline);
    }

    public static void ReadLine(DataInput @in, BytesRefBuilder scratch)
    {
        int upto = 0;
        while (true)
        {
            byte b = @in.ReadByte();
            scratch.Grow(1 + upto);
            if (b == Escape)
            {
                scratch.SetByteAt(upto++, @in.ReadByte());
            }
            else
            {
                if (b == Newline)
                {
                    break;
                }
                else
                {
                    scratch.SetByteAt(upto++, b);
                }
            }
        }

        scratch.SetLength(upto);
    }

    public static void WriteChecksum(IndexOutput @out, BytesRefBuilder scratch)
    {
        // Pad with zeros so different checksum values use the
        // same number of bytes
        // (BaseIndexFileFormatTestCase.testMergeStability cares):
        string checksum = String.Format(Locale.Root, "{0:D20}", @out.GetChecksum());
        Write(@out, SimpleTextUtil.checksum);
        Write(@out, checksum, scratch);
        WriteNewline(@out);
    }

    public static void CheckFooter(ChecksumIndexInput input)
    {
        BytesRefBuilder scratch = new BytesRefBuilder();
        string expectedChecksum = String.Format(Locale.Root, "{0:D20}", input.GetChecksum());
        ReadLine(input, scratch);
        if (StringHelper.StartsWith(scratch.Get(), checksum) == false)
        {
            throw new CorruptIndexException("SimpleText failure: expected checksum line but got " + scratch.Get().Utf8ToString(), input);
        }

        string actualChecksum = new BytesRef(scratch.Bytes(), checksum.length, scratch.Length() - checksum.length).Utf8ToString();
        if (!expectedChecksum.Equals(actualChecksum))
        {
            throw new CorruptIndexException("SimpleText checksum failure: " + actualChecksum + " != " + expectedChecksum, input);
        }

        if (input.Length() != input.GetFilePointer())
        {
            throw new CorruptIndexException("Unexpected stuff at the end of file, please be careful with your text editor!", input);
        }
    }

    /// <summary>
    /// Inverse of <c>BytesRef.ToString</c>.
    /// </summary>
    public static BytesRef FromBytesRefString(string s)
    {
        if (s.Length < 2)
        {
            throw new ArgumentException("string " + s + " was not created from BytesRef.toString?");
        }

        if (s.CharAt(0) != '[' || s.CharAt(s.Length - 1) != ']')
        {
            throw new ArgumentException("string " + s + " was not created from BytesRef.toString?");
        }

        if (s.Length == 2)
        {
            return new BytesRef(BytesRef.EmptyBytes);
        }

        string[] parts = s.SubstringFromTo(1, s.Length - 1).Split(" ");
        byte[] bytes = new byte[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            bytes[i] = (byte)Convert.ToInt32(parts[i], 16);
        }

        return new BytesRef(bytes);
    }
}
