using Lucene.Codecs;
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
using System.Globalization;

namespace Lucene.Codecs.Simpletext;
public class SimpleTextStoredFieldsWriter : StoredFieldsWriter
{
    private int numDocsWritten = 0;
    private Lucene.Store.IndexOutput @out;
    internal static readonly string FIELDS_EXTENSION = "fld";
    internal static readonly BytesRef TYPE_STRING = new BytesRef("string");
    internal static readonly BytesRef TYPE_BINARY = new BytesRef("binary");
    internal static readonly BytesRef TYPE_INT = new BytesRef("int");
    internal static readonly BytesRef TYPE_LONG = new BytesRef("long");
    internal static readonly BytesRef TYPE_FLOAT = new BytesRef("float");
    internal static readonly BytesRef TYPE_DOUBLE = new BytesRef("double");
    internal static readonly BytesRef END = new BytesRef("END");
    internal static readonly BytesRef DOC = new BytesRef("doc ");
    internal static readonly BytesRef FIELD = new BytesRef("  field ");
    internal static readonly BytesRef NAME = new BytesRef("    name ");
    internal static readonly BytesRef TYPE = new BytesRef("    type ");
    internal static readonly BytesRef VALUE = new BytesRef("    value ");
    private readonly BytesRefBuilder scratch = new BytesRefBuilder();
    public SimpleTextStoredFieldsWriter(Lucene.Store.Directory directory, string segment, Lucene.Store.IOContext context)
    {
        try
        {
            @out = directory.CreateOutput(IndexFileNames.SegmentFileName(segment, "", FIELDS_EXTENSION), context);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    public override void StartDocument()
    {
        Write(DOC);
        Write(Convert.ToString(numDocsWritten, CultureInfo.InvariantCulture));
        NewLine();
        numDocsWritten++;
    }

    public override void WriteField(FieldInfo info, int value)
    {
        WriteField(info);
        Write(TYPE);
        Write(TYPE_INT);
        NewLine();
        Write(VALUE);
        Write(Convert.ToString(value, CultureInfo.InvariantCulture));
        NewLine();
    }

    public override void WriteField(FieldInfo info, long value)
    {
        WriteField(info);
        Write(TYPE);
        Write(TYPE_LONG);
        NewLine();
        Write(VALUE);
        Write(Convert.ToString(value, CultureInfo.InvariantCulture));
        NewLine();
    }

    public override void WriteField(FieldInfo info, float value)
    {
        WriteField(info);
        Write(TYPE);
        Write(TYPE_FLOAT);
        NewLine();
        Write(VALUE);
        Write(Convert.ToString(value, CultureInfo.InvariantCulture));
        NewLine();
    }

    public override void WriteField(FieldInfo info, double value)
    {
        WriteField(info);
        Write(TYPE);
        Write(TYPE_DOUBLE);
        NewLine();
        Write(VALUE);
        Write(Convert.ToString(value, CultureInfo.InvariantCulture));
        NewLine();
    }

    public override void WriteField(FieldInfo info, BytesRef value)
    {
        WriteField(info);
        Write(TYPE);
        Write(TYPE_BINARY);
        NewLine();
        Write(VALUE);
        Write(value);
        NewLine();
    }

    public override void WriteField(FieldInfo info, string value)
    {
        WriteField(info);
        Write(TYPE);
        Write(TYPE_STRING);
        NewLine();
        Write(VALUE);
        Write(value);
        NewLine();
    }

    private void WriteField(FieldInfo info)
    {
        Write(FIELD);
        Write(Convert.ToString(info.number, CultureInfo.InvariantCulture));
        NewLine();
        Write(NAME);
        Write(info.name);
        NewLine();
    }

    public override void Finish(int numDocs)
    {
        if (numDocsWritten != numDocs)
        {
            throw new Exception("mergeFields produced an invalid result: docCount is " + numDocs + " but only saw " + numDocsWritten + " file=" + @out.ToString() + "; now aborting this merge to prevent index corruption");
        }

        Write(END);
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

    public override long RamBytesUsed()
    {
        // something > 0
        return sizeof(int);
    }
}