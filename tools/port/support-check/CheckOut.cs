using System.Globalization;
using Lucene.Support;

namespace SupportCheck;

internal sealed class CheckOut
{
    private ulong digest = 0xCBF29CE484222325UL;
    private long calls;
    private readonly TextWriter writer;

    public CheckOut(TextWriter? writer = null)
    {
        this.writer = writer ?? Console.Out;
    }

    public void Section(string name)
    {
        calls = 0;
        ResetDigest();
        writer.Write("SECTION ");
        writer.Write(name);
        writer.Write('\n');
    }

    public void EndSection(string name)
    {
        writer.Write("DONE ");
        writer.Write(name);
        writer.Write(" calls=");
        writer.Write(calls.ToString(CultureInfo.InvariantCulture));
        writer.Write('\n');
    }

    public void Count(long n = 1) => calls += n;

    public void Line(string tag, string value)
    {
        writer.Write(tag);
        writer.Write('=');
        writer.Write(value);
        writer.Write('\n');
    }

    public void Line(string tag, bool value) => Line(tag, value ? "true" : "false");

    public void Line(string tag, int value) => Line(tag, value.ToString(CultureInfo.InvariantCulture));

    public void Line(string tag, long value) => Line(tag, value.ToString(CultureInfo.InvariantCulture));

    public void ResetDigest() => digest = 0xCBF29CE484222325UL;

    public void Mix(long value)
    {
        unchecked
        {
            digest = (digest ^ (ulong)value) * 0x9E3779B97F4A7C15UL;
            digest ^= digest >> 32;
        }
    }

    public void Mix(int value) => Mix((long)value);

    public void Mix(bool value) => Mix(value ? 1L : 0L);

    public void Mix(string? value)
    {
        if (value is null)
        {
            Mix(0x5555AAAA5555AAAAL);
            return;
        }
        Mix(value.Length);
        for (int i = 0; i < value.Length; i++)
            Mix(value[i]);
    }

    public void MixDouble(double value) => Mix(BitConverter.DoubleToInt64Bits(value));

    public void MixFloat(float value) => Mix(BitConverter.SingleToInt32Bits(value));

    public void DigestLine(string tag)
    {
        Line(tag, digest.ToString("x16", CultureInfo.InvariantCulture));
        ResetDigest();
    }

    public string Catch(Action action)
    {
        calls++;
        try
        {
            action();
            return "OK";
        }
        catch (Exception ex)
        {
            return TagException(ex);
        }
    }

    public string CatchVal<T>(Func<T> func, Func<T, string> format)
    {
        calls++;
        try
        {
            return "OK:" + format(func());
        }
        catch (Exception ex)
        {
            return TagException(ex);
        }
    }

    public static string TagException(Exception ex) => ex switch
    {
        NullReferenceException => "NPE",
        ArgumentNullException => "NPE",
        IndexOutOfRangeException => "IOOBE",
        ArgumentOutOfRangeException => "AOORE",
        ArgumentException => "IAE",
        NoSuchElementException => "NSEE",
        NotSupportedException => "UOE",
        InvalidOperationException => "ISE",
        ConcurrentModificationException => "CME",
        InvalidCastException => "CCE",
        KeyNotFoundException => "KNFE",
        NotImplementedException => "NIE",
        OverflowException => "OVF",
        ArithmeticException => "OVF",
        BufferUnderflowException => "BUE",
        BufferOverflowException => "BOE",
        FileAlreadyExistsException => "FAEE",
        FileNotFoundException => "FNFE",
        AccessDeniedException => "ADE",
        DataFormatException => "DFE",
        ParseException => "PE",
        ExecutionException => "EE",
        CompletionException => "CE",
        TimeoutException => "TE",
        RejectedExecutionException => "REE",
        OperationCanceledException => "CANC",
        SynchronizationLockException => "IMSE",
        ThreadInterruptedException => "IE",
        IOException => "IOE",
        _ => "EX:" + ex.GetType().Name,
    };

    public static string FmtNullable(object? o) => o switch
    {
        null => "null",
        bool b => b ? "true" : "false",
        double d => (double.IsNaN(d) ? 0x7FF8000000000000L : BitConverter.DoubleToInt64Bits(d)).ToString("x16", CultureInfo.InvariantCulture),
        float f => (float.IsNaN(f) ? 0x7FC00000 : BitConverter.SingleToInt32Bits(f)).ToString("x8", CultureInfo.InvariantCulture),
        string s => s,
        IFormattable fmt => fmt.ToString(null, CultureInfo.InvariantCulture),
        _ => o.ToString() ?? "null",
    };
}
