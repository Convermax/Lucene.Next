using Lucene.Store;
using System.Globalization;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.SimpleText;

/// <summary>
/// <para>
/// Writes plain-text stored fields.
/// </para>
/// <para>
/// <b>FOR RECREATIONAL USE ONLY</b>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SimpleTextStoredFieldsWriter : StoredFieldsWriter
{
    private int numDocsWritten = 0;
    private IndexOutput @out;
    internal static readonly string FieldsExtension = "fld";
    internal static readonly BytesRef TypeString = new BytesRef("string");
    internal static readonly BytesRef TypeBinary = new BytesRef("binary");
    internal static readonly BytesRef TypeInt = new BytesRef("int");
    internal static readonly BytesRef TypeLong = new BytesRef("long");
    internal static readonly BytesRef TypeFloat = new BytesRef("float");
    internal static readonly BytesRef TypeDouble = new BytesRef("double");
    internal static readonly BytesRef End = new BytesRef("END");
    internal static readonly BytesRef Doc = new BytesRef("doc ");
    internal static readonly BytesRef field = new BytesRef("  field ");
    internal static readonly BytesRef Name = new BytesRef("    name ");
    internal static readonly BytesRef type = new BytesRef("    type ");
    internal static readonly BytesRef value = new BytesRef("    value ");
    private readonly BytesRefBuilder scratch = new BytesRefBuilder();
    public SimpleTextStoredFieldsWriter(Directory directory, string segment, IOContext context)
    {
        try
        {
            @out = directory.CreateOutput(IndexFileNames.SegmentFileName(segment, "", FieldsExtension), context);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    public override void StartDocument()
    {
        Write(Doc);
        Write(Convert.ToString(numDocsWritten, CultureInfo.InvariantCulture));
        NewLine();
        numDocsWritten++;
    }

    public override void WriteField(FieldInfo info, int value)
    {
        WriteField(info);
        Write(type);
        Write(TypeInt);
        NewLine();
        Write(SimpleTextStoredFieldsWriter.value);
        Write(Convert.ToString(value, CultureInfo.InvariantCulture));
        NewLine();
    }

    public override void WriteField(FieldInfo info, long value)
    {
        WriteField(info);
        Write(type);
        Write(TypeLong);
        NewLine();
        Write(SimpleTextStoredFieldsWriter.value);
        Write(Convert.ToString(value, CultureInfo.InvariantCulture));
        NewLine();
    }

    public override void WriteField(FieldInfo info, float value)
    {
        WriteField(info);
        Write(type);
        Write(TypeFloat);
        NewLine();
        Write(SimpleTextStoredFieldsWriter.value);
        Write(Convert.ToString(value, CultureInfo.InvariantCulture));
        NewLine();
    }

    public override void WriteField(FieldInfo info, double value)
    {
        WriteField(info);
        Write(type);
        Write(TypeDouble);
        NewLine();
        Write(SimpleTextStoredFieldsWriter.value);
        Write(Convert.ToString(value, CultureInfo.InvariantCulture));
        NewLine();
    }

    public override void WriteField(FieldInfo info, BytesRef value)
    {
        WriteField(info);
        Write(type);
        Write(TypeBinary);
        NewLine();
        Write(SimpleTextStoredFieldsWriter.value);
        Write(value);
        NewLine();
    }

    public override void WriteField(FieldInfo info, string value)
    {
        WriteField(info);
        Write(type);
        Write(TypeString);
        NewLine();
        Write(SimpleTextStoredFieldsWriter.value);
        Write(value);
        NewLine();
    }

    private void WriteField(FieldInfo info)
    {
        Write(field);
        Write(Convert.ToString(info.Number, CultureInfo.InvariantCulture));
        NewLine();
        Write(Name);
        Write(info.Name);
        NewLine();
    }

    public override void Finish(int numDocs)
    {
        if (numDocsWritten != numDocs)
        {
            throw new Exception("mergeFields produced an invalid result: docCount is " + numDocs + " but only saw " + numDocsWritten + " file=" + @out.ToString() + "; now aborting this merge to prevent index corruption");
        }

        Write(End);
        NewLine();
        SimpleTextUtil.WriteChecksum(@out, scratch);
    }

    public override void Dispose()
    {
        try
        {
            IOUtils.Dispose(@out);
        }
        finally
        {
            @out = null;
        }
    }

    private void Write(string s)
    {
        SimpleTextUtil.Write(@out, s, scratch);
    }

    private void Write(BytesRef bytes)
    {
        SimpleTextUtil.Write(@out, bytes);
    }

    private void NewLine()
    {
        SimpleTextUtil.WriteNewline(@out);
    }

    public override long RamBytesUsed
    {
        get
        {
            // something > 0
            return sizeof(int);
        }
    }
}
