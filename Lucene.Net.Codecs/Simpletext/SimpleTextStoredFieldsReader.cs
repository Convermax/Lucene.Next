using static Org.Apache.Lucene.Codecs.Simpletext.SimpleTextStoredFieldsWriter;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Codecs.Simpletext;
public class SimpleTextStoredFieldsReader : StoredFieldsReader
{
    private long[] offsets;
    /* docid -> offset in .fld file */
    private IndexInput @in;
    private BytesRefBuilder scratch = new BytesRefBuilder();
    private CharsRefBuilder scratchUTF16 = new CharsRefBuilder();
    private readonly FieldInfos fieldInfos;
    public SimpleTextStoredFieldsReader(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo si, FieldInfos fn, Org.Apache.Lucene.Store.IOContext context)
    {
        this.fieldInfos = fn;
        bool success = false;
        try
        {
            @in = directory.OpenInput(IndexFileNames.SegmentFileName(si.name, "", SimpleTextStoredFieldsWriter.FIELDS_EXTENSION), context);
            success = true;
        }
        finally
        {
            if (!success)
            {
                try
                {
                    Dispose();
                }
                catch (Exception t)
                {
                } // ensure we throw our original exception
            }
        }

        ReadIndex(si.MaxDoc());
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
        Org.Apache.Lucene.Store.ChecksumIndexInput input = new BufferedChecksumIndexInput(@in);
        offsets = new long[size];
        int upto = 0;
        while (!scratch.Get().Equals(END))
        {
            SimpleTextUtil.ReadLine(input, scratch);
            if (StringHelper.StartsWith(scratch.Get(), DOC))
            {
                offsets[upto] = input.GetFilePointer();
                upto++;
            }
        }

        SimpleTextUtil.CheckFooter(input);
        if (!(upto == offsets.Length))
            Debug.Fail("upto==offsets.length");
    }

    public override void Document(int n, StoredFieldVisitor visitor)
    {
        @in.Seek(offsets[n]);
        while (true)
        {
            ReadLine();
            if (StringHelper.StartsWith(scratch.Get(), FIELD) == false)
            {
                break;
            }

            int fieldNumber = ParseIntAt(FIELD.length);
            FieldInfo fieldInfo = fieldInfos.FieldInfo(fieldNumber);
            ReadLine();
            if (!(StringHelper.StartsWith(scratch.Get(), NAME)))
                Debug.Fail("StringHelper.StartsWith(scratch.Get(),NAME)");
            ReadLine();
            if (!(StringHelper.StartsWith(scratch.Get(), TYPE)))
                Debug.Fail("StringHelper.StartsWith(scratch.Get(),TYPE)");
            BytesRef type;
            if (EqualsAt(TYPE_STRING, scratch.Get(), TYPE.length))
            {
                type = TYPE_STRING;
            }
            else if (EqualsAt(TYPE_BINARY, scratch.Get(), TYPE.length))
            {
                type = TYPE_BINARY;
            }
            else if (EqualsAt(TYPE_INT, scratch.Get(), TYPE.length))
            {
                type = TYPE_INT;
            }
            else if (EqualsAt(TYPE_LONG, scratch.Get(), TYPE.length))
            {
                type = TYPE_LONG;
            }
            else if (EqualsAt(TYPE_FLOAT, scratch.Get(), TYPE.length))
            {
                type = TYPE_FLOAT;
            }
            else if (EqualsAt(TYPE_DOUBLE, scratch.Get(), TYPE.length))
            {
                type = TYPE_DOUBLE;
            }
            else
            {
                throw new Exception("unknown field type");
            }

            switch (visitor.NeedsField(fieldInfo))
            {
                case YES:
                    ReadField(type, fieldInfo, visitor);
                    break;
                case NO:
                    ReadLine();
                    if (!(StringHelper.StartsWith(scratch.Get(), VALUE)))
                        Debug.Fail("StringHelper.StartsWith(scratch.Get(),VALUE)");
                    break;
                case STOP:
                    return;
            }
        }
    }

    private void ReadField(BytesRef type, FieldInfo fieldInfo, StoredFieldVisitor visitor)
    {
        ReadLine();
        if (!(StringHelper.StartsWith(scratch.Get(), VALUE)))
            Debug.Fail("StringHelper.StartsWith(scratch.Get(),VALUE)");
        if (type == TYPE_STRING)
        {
            byte[] bytes = new byte[scratch.Length() - VALUE.length];
            Array.Copy(scratch.Bytes(), VALUE.length, bytes, 0, bytes.Length);
            visitor.StringField(fieldInfo, new string (bytes, StandardCharsets.UTF_8));
        }
        else if (type == TYPE_BINARY)
        {
            byte[] copy = new byte[scratch.Length() - VALUE.length];
            Array.Copy(scratch.Bytes(), VALUE.length, copy, 0, copy.Length);
            visitor.BinaryField(fieldInfo, copy);
        }
        else if (type == TYPE_INT)
        {
            scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), VALUE.length, scratch.Length() - VALUE.length);
            visitor.IntField(fieldInfo, int.Parse(scratchUTF16.ToString()));
        }
        else if (type == TYPE_LONG)
        {
            scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), VALUE.length, scratch.Length() - VALUE.length);
            visitor.LongField(fieldInfo, long.Parse(scratchUTF16.ToString()));
        }
        else if (type == TYPE_FLOAT)
        {
            scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), VALUE.length, scratch.Length() - VALUE.length);
            visitor.FloatField(fieldInfo, Float.ParseFloat(scratchUTF16.ToString()));
        }
        else if (type == TYPE_DOUBLE)
        {
            scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), VALUE.length, scratch.Length() - VALUE.length);
            visitor.DoubleField(fieldInfo, Double.ParseDouble(scratchUTF16.ToString()));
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
        scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), offset, scratch.Length() - offset);
        return ArrayUtil.ParseInt(scratchUTF16.Chars(), 0, scratchUTF16.Length());
    }

    private bool EqualsAt(BytesRef a, BytesRef b, int bOffset)
    {
        return a.length == b.length - bOffset && DummyArrays.Equals(a.bytes, a.offset, a.offset + a.length, b.bytes, b.offset + bOffset, b.offset + b.length);
    }

    public override string ToString()
    {
        return GetType().GetSimpleName();
    }

    public override void CheckIntegrity()
    {
    }
}