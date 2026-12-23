using J2N.Globalization;
using J2N.IO;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace J2N;

public static class StreamUtils
{
    public static void Println(this TextWriter stream, string val)
    {
        stream.WriteLine(val);
    }
    public static void Println(this TextWriter stream, object val)
    {
        stream.WriteLine(val.ToString());
    }
    public static void Println(this TextWriter stream, int val)
    {
        stream.WriteLine(val);
    }
    public static void Println(this Stream stream, string val)
    {
        stream.Write(Encoding.UTF8.GetBytes((val ?? "null") + Environment.NewLine));
        stream.Flush();
    }
    public static void Println(this Stream stream)
    {
        stream.Write(Encoding.UTF8.GetBytes(Environment.NewLine));
        stream.Flush();
    }
    public static void Println(this TextWriter stream)
    {
        stream.WriteLine();
    }
    public static string ToString(this MemoryStream stream, Encoding enc)
    {
        return enc.GetString(stream.ToArray());
    }
    public static long Skip(this Stream stream, long toSkip)
    {
        var buffer = new byte[Math.Min(8192, Math.Max(0, toSkip))];
        long skipped = 0;
        while (skipped < toSkip)
        {
            int read = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, toSkip - skipped));
            if (read == 0)
                break;
            skipped += read;
        }
        return skipped;
    }
    public static void Printf(this Stream stream, string val, params object[] args)
    {
        throw new NotImplementedException();
    }
    public static void Printf(this Stream stream,IFormatProvider loc, string val, params object[] args)
    {
        throw new NotImplementedException();
    }
    public static void Printf(this TextWriter stream, CultureInfo loc, string val, params object[] args)
    {
    }
    public static void Printf(this TextWriter stream, string val, params object[] args)
    {
    }
    public static void Print(this Stream stream, string val)
    {
        throw new NotImplementedException();
    }
    public static void Write(this Stream stream, int val)
    {
        stream.WriteByte((byte)val);
    }
    public static void Mark(this Stream stream, int readlimit)
    {
        throw new NotImplementedException();
    }
    public static void Reset(this Stream stream)
    {
        throw new NotImplementedException();
    }
    public static byte[] ReadNBytes(this Stream stream, int count)
    {
        var res = new byte[count];
        stream.Read(res, 0 , count);
        return res;
    }
    public static bool MarkSupported(this Stream stream)
    {
        throw new NotImplementedException();
    }
    public static void Print(this TextWriter stream, string val)
    {
        stream.Write(val);
    }
    public static void Print(this TextWriter stream, int val)
    {
        stream.Print(val.ToString(CultureInfo.InvariantCulture));
    }
    public static void Format(this TextWriter stream, CultureInfo info, string val, params object[] args)
    {
        throw new NotImplementedException();
    }
    public static long ReadVLong(this TextReader stream)
    {
        throw new NotImplementedException();
    }
    public static int ReadVInt(this TextReader stream)
    {
        throw new NotImplementedException();
    }
    public static byte ReadByte(this TextReader stream)
    {
        throw new NotImplementedException();
    }
    public static List<string> Lines(this TextReader stream)
    {
        var result = new List<string>();
        string line = null;
        while((line = stream.ReadLine()) != null)
        {
            result.Add(line);
        }
        return result;
    }
    public static int Read(this Stream stream)
    {
        return stream.ReadByte();
    }
    public static int Available(this Stream stream)
    {
        return (int)stream.Length;
    }
    public static StreamWriter WithFlush(this StreamWriter stream)
    {
        stream.AutoFlush = true;
        return stream;
    }
    public static long ReadLong(this DataInputStream stream)
    {
        // DataInputStream.ReadInt64 is big-endian, as in Java, and throws at end of stream.
        return stream.ReadInt64();
    }
    public static void TransferTo(this TextReader src, TextWriter dst)
    {
        dst.Write(src.ReadToEnd());
    }
}
