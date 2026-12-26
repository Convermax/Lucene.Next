using System.Globalization;
using System.Text;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Codecs.SimpleText.SimpleTextStoredFieldsWriter;

namespace Lucene.Codecs.SimpleText;

/// <summary>
/// <para>
/// reads plaintext stored fields
/// </para>
/// <para>
/// <b>FOR RECREATIONAL USE ONLY</b>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SimpleTextStoredFieldsReader : StoredFieldsReader
{
    private long[] offsets;
    /* docid -> offset in .fld file */
    private IndexInput @in;
    private BytesRefBuilder scratch = new BytesRefBuilder();
    private CharsRefBuilder scratchUTF16 = new CharsRefBuilder();
    private readonly FieldInfos fieldInfos;
    public SimpleTextStoredFieldsReader(Directory directory, SegmentInfo si, FieldInfos fn, IOContext context)
    {
        this.fieldInfos = fn;
        try
        {
            @in = directory.OpenInput(IndexFileNames.SegmentFileName(si.Name, "", SimpleTextStoredFieldsWriter.FieldsExtension), context);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }

        ReadIndex(si.MaxDoc);
    }

    // used by clone
    internal SimpleTextStoredFieldsReader(long[] offsets, IndexInput @in, FieldInfos fieldInfos)
    {
        this.offsets = offsets;
        this.@in = @in;
        this.fieldInfos = fieldInfos;
    }

    // we don't actually write a .fdx-like index, instead we read the
    // stored fields file in entirety up-front and save the offsets
    // so we can seek to the documents later.
    private void ReadIndex(int size)
    {
        ChecksumIndexInput input = new BufferedChecksumIndexInput(@in);
        offsets = new long[size];
        int upto = 0;
        while (!scratch.Get().Equals(End))
        {
            SimpleTextUtil.ReadLine(input, scratch);
            if (StringHelper.StartsWith(scratch.Get(), Doc))
            {
                offsets[upto] = input.FilePointer;
                upto++;
            }
        }

        SimpleTextUtil.CheckFooter(input);
        if (Asserts.Enabled && !(upto == offsets.Length))
            throw new InvalidOperationException("upto==offsets.length");
    }

    public override void VisitDocument(int n, StoredFieldVisitor visitor)
    {
        @in.Seek(offsets[n]);
        while (true)
        {
            ReadLine();
            if (StringHelper.StartsWith(scratch.Get(), field) == false)
            {
                break;
            }

            int fieldNumber = ParseIntAt(field.Length);
            FieldInfo fieldInfo = fieldInfos.GetFieldInfo(fieldNumber);
            ReadLine();
            if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), Name))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),NAME)");
            ReadLine();
            if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SimpleTextStoredFieldsWriter.type))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),TYPE)");
            BytesRef type;
            if (EqualsAt(TypeString, scratch.Get(), SimpleTextStoredFieldsWriter.type.Length))
            {
                type = TypeString;
            }
            else if (EqualsAt(TypeBinary, scratch.Get(), SimpleTextStoredFieldsWriter.type.Length))
            {
                type = TypeBinary;
            }
            else if (EqualsAt(TypeInt, scratch.Get(), SimpleTextStoredFieldsWriter.type.Length))
            {
                type = TypeInt;
            }
            else if (EqualsAt(TypeLong, scratch.Get(), SimpleTextStoredFieldsWriter.type.Length))
            {
                type = TypeLong;
            }
            else if (EqualsAt(TypeFloat, scratch.Get(), SimpleTextStoredFieldsWriter.type.Length))
            {
                type = TypeFloat;
            }
            else if (EqualsAt(TypeDouble, scratch.Get(), SimpleTextStoredFieldsWriter.type.Length))
            {
                type = TypeDouble;
            }
            else
            {
                throw new Exception("unknown field type");
            }

            switch (visitor.NeedsField(fieldInfo))
            {
                case StoredFieldVisitor.Status.Yes:
                    ReadField(type, fieldInfo, visitor);
                    break;
                case StoredFieldVisitor.Status.No:
                    ReadLine();
                    if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), value))
                        throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),VALUE)");
                    break;
                case StoredFieldVisitor.Status.Stop:
                    return;
            }
        }
    }

    private void ReadField(BytesRef type, FieldInfo fieldInfo, StoredFieldVisitor visitor)
    {
        ReadLine();
        if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), value))
            throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),VALUE)");
        if (type == TypeString)
        {
            byte[] bytes = new byte[scratch.Length - value.Length];
            Array.Copy(scratch.Bytes, value.Length, bytes, 0, bytes.Length);
            visitor.StringField(fieldInfo, Encoding.UTF8.GetString(bytes));
        }
        else if (type == TypeBinary)
        {
            byte[] copy = new byte[scratch.Length - value.Length];
            Array.Copy(scratch.Bytes, value.Length, copy, 0, copy.Length);
            visitor.BinaryField(fieldInfo, copy);
        }
        else if (type == TypeInt)
        {
            scratchUTF16.CopyUTF8Bytes(scratch.Bytes, value.Length, scratch.Length - value.Length);
            visitor.IntField(fieldInfo, int.Parse(scratchUTF16.ToString(), CultureInfo.InvariantCulture));
        }
        else if (type == TypeLong)
        {
            scratchUTF16.CopyUTF8Bytes(scratch.Bytes, value.Length, scratch.Length - value.Length);
            visitor.LongField(fieldInfo, long.Parse(scratchUTF16.ToString(), CultureInfo.InvariantCulture));
        }
        else if (type == TypeFloat)
        {
            scratchUTF16.CopyUTF8Bytes(scratch.Bytes, value.Length, scratch.Length - value.Length);
            visitor.FloatField(fieldInfo, float.Parse(scratchUTF16.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture));
        }
        else if (type == TypeDouble)
        {
            scratchUTF16.CopyUTF8Bytes(scratch.Bytes, value.Length, scratch.Length - value.Length);
            visitor.DoubleField(fieldInfo, double.Parse(scratchUTF16.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture));
        }
    }

    public override StoredFieldsReader Clone()
    {
        if (@in == null)
        {
            throw new ObjectDisposedException("this FieldsReader is closed");
        }

        return new SimpleTextStoredFieldsReader(offsets, @in.Clone(), fieldInfos);
    }

    public override void Dispose()
    {
        try
        {
            IOUtils.Dispose(@in);
        }
        finally
        {
            @in = null;
            offsets = null;
        }
    }

    private void ReadLine()
    {
        SimpleTextUtil.ReadLine(@in, scratch);
    }

    private int ParseIntAt(int offset)
    {
        scratchUTF16.CopyUTF8Bytes(scratch.Bytes, offset, scratch.Length - offset);
        return ArrayUtil.ParseInt(scratchUTF16.Chars, 0, scratchUTF16.Length);
    }

    private bool EqualsAt(BytesRef a, BytesRef b, int bOffset)
    {
        return a.Length == b.Length - bOffset && Arrays.Equals(a.Bytes, a.Offset, a.Offset + a.Length, b.Bytes, b.Offset + bOffset, b.Offset + b.Length);
    }

    public override string ToString()
    {
        return GetType().GetSimpleName();
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
    }
}
