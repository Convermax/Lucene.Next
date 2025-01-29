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

namespace System;

public static class StreamUtils
{
    public static void Println(this TextWriter stream, string val)
    {
        stream.Write(val);
    }
    public static void Println(this TextWriter stream, object val)
    {
        throw new NotImplementedException();
    }
    public static void Println(this Stream stream, string val)
    {
        throw new NotImplementedException();
    }
    public static string ToString(this MemoryStream stream, Charset val)
    {
        throw new NotImplementedException();
    }
    public static void Println(this Stream stream)
    {
        throw new NotImplementedException();
    }
    public static void Println(this TextWriter stream)
    {
        throw new NotImplementedException();
    }
    public static string ToString(this MemoryStream stream, Encoding enc)
    {
        throw new NotImplementedException();
    }
    public static long Skip(this Stream stream, long toSkip)
    {
        throw new NotImplementedException();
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
    public static void Print(this Stream stream, string val)
    {
        throw new NotImplementedException();
    }
    public static void Write(this Stream stream, int val)
    {
        throw new NotImplementedException();
    }
    public static void Mark(this Stream stream, int readlimit)
    {
        throw new NotImplementedException();
    }
    public static void Reset(this Stream stream)
    {
        throw new NotImplementedException();
    }
    public static bool MarkSupported(this Stream stream)
    {
        throw new NotImplementedException();
    }
    public static void Print(this TextWriter stream, string val)
    {
        throw new NotImplementedException();
    }
    public static void Print(this TextWriter stream, int val)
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
        throw new NotImplementedException();
    }
    public static int Read(this Stream stream)
    {
        throw new NotImplementedException();
    }
    public static int Available(this Stream stream)
    {
        throw new NotImplementedException();
    }
    public static long ReadLong(this DataInputStream stream)
    {
        throw new NotImplementedException();
    }
}
