using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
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

namespace Lucene.Codecs.Simpletext;
internal class SimpleTextUtil
{
    public static readonly byte NEWLINE = 10;
    public static readonly byte ESCAPE = 92;
    internal static readonly BytesRef CHECKSUM = new BytesRef("checksum ");
    public static void Write(Lucene.Store.DataOutput @out, string s, BytesRefBuilder scratch)
    {
        scratch.CopyChars(CharBuffer.Wrap(s), 0, s.Length);
        Write(@out, scratch.Get());
    }

    public static void Write(Lucene.Store.DataOutput @out, BytesRef b)
    {
        for (int i = 0; i < b.length; i++)
        {
            byte bx = b.bytes[b.offset + i];
            if (bx == NEWLINE || bx == ESCAPE)
            {
                @out.WriteByte(ESCAPE);
            }

            @out.WriteByte(bx);
        }
    }

    public static void WriteNewline(Lucene.Store.DataOutput @out)
    {
        @out.WriteByte(NEWLINE);
    }

    public static void ReadLine(Lucene.Store.DataInput @in, BytesRefBuilder scratch)
    {
        int upto = 0;
        while (true)
        {
            byte b = @in.ReadByte();
            scratch.Grow(1 + upto);
            if (b == ESCAPE)
            {
                scratch.SetByteAt(upto++, @in.ReadByte());
            }
            else
            {
                if (b == NEWLINE)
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

    public static void WriteChecksum(Lucene.Store.IndexOutput @out, BytesRefBuilder scratch)
    {
        // Pad with zeros so different checksum values use the
        // same number of bytes
        // (BaseIndexFileFormatTestCase.testMergeStability cares):
        string checksum = String.Format(Locale.ROOT, "{0:D20}", @out.GetChecksum());
        Write(@out, CHECKSUM);
        Write(@out, checksum, scratch);
        WriteNewline(@out);
    }

    public static void CheckFooter(Lucene.Store.ChecksumIndexInput input)
    {
        BytesRefBuilder scratch = new BytesRefBuilder();
        string expectedChecksum = String.Format(Locale.ROOT, "{0:D20}", input.GetChecksum());
        ReadLine(input, scratch);
        if (StringHelper.StartsWith(scratch.Get(), CHECKSUM) == false)
        {
            throw new Lucene.Index.CorruptIndexException("SimpleText failure: expected checksum line but got " + scratch.Get().Utf8ToString(), input);
        }

        string actualChecksum = new BytesRef(scratch.Bytes(), CHECKSUM.length, scratch.Length() - CHECKSUM.length).Utf8ToString();
        if (!expectedChecksum.Equals(actualChecksum))
        {
            throw new Lucene.Index.CorruptIndexException("SimpleText checksum failure: " + actualChecksum + " != " + expectedChecksum, input);
        }

        if (input.Length() != input.GetFilePointer())
        {
            throw new Lucene.Index.CorruptIndexException("Unexpected stuff at the end of file, please be careful with your text editor!", input);
        }
    }

    /// <summary>
    /// Inverse of {@link BytesRef#toString}.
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
            return new BytesRef(BytesRef.EMPTY_BYTES);
        }

        string[] parts = s.SubstringFromTo(1, s.Length - 1).Split(" ");
        byte[] bytes = new byte[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            bytes[i] = (byte)(Convert.ToInt32(parts[i], 16));
        }

        return new BytesRef(bytes);
    }
}