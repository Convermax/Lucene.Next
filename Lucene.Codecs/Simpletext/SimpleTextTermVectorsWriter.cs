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
public class SimpleTextTermVectorsWriter : TermVectorsWriter
{
    internal static readonly BytesRef END = new BytesRef("END");
    internal static readonly BytesRef DOC = new BytesRef("doc ");
    internal static readonly BytesRef NUMFIELDS = new BytesRef("  numfields ");
    internal static readonly BytesRef FIELD = new BytesRef("  field ");
    internal static readonly BytesRef FIELDNAME = new BytesRef("    name ");
    internal static readonly BytesRef FIELDPOSITIONS = new BytesRef("    positions ");
    internal static readonly BytesRef FIELDOFFSETS = new BytesRef("    offsets   ");
    internal static readonly BytesRef FIELDPAYLOADS = new BytesRef("    payloads  ");
    internal static readonly BytesRef FIELDTERMCOUNT = new BytesRef("    numterms ");
    internal static readonly BytesRef TERMTEXT = new BytesRef("    term ");
    internal static readonly BytesRef TERMFREQ = new BytesRef("      freq ");
    internal static readonly BytesRef POSITION = new BytesRef("      position ");
    internal static readonly BytesRef PAYLOAD = new BytesRef("        payload ");
    internal static readonly BytesRef STARTOFFSET = new BytesRef("        startoffset ");
    internal static readonly BytesRef ENDOFFSET = new BytesRef("        endoffset ");
    internal static readonly string VECTORS_EXTENSION = "tvc";
    private Lucene.Store.IndexOutput @out;
    private int numDocsWritten = 0;
    private readonly BytesRefBuilder scratch = new BytesRefBuilder();
    private bool offsets;
    private bool positions;
    private bool payloads;
    public SimpleTextTermVectorsWriter(Lucene.Store.Directory directory, string segment, Lucene.Store.IOContext context)
    {
        try
        {
            @out = directory.CreateOutput(IndexFileNames.SegmentFileName(segment, "", VECTORS_EXTENSION), context);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    public override void StartDocument(int numVectorFields)
    {
        Write(DOC);
        Write(Convert.ToString(numDocsWritten, CultureInfo.InvariantCulture));
        NewLine();
        Write(NUMFIELDS);
        Write(Convert.ToString(numVectorFields, CultureInfo.InvariantCulture));
        NewLine();
        numDocsWritten++;
    }

    public override void StartField(FieldInfo info, int numTerms, bool positions, bool offsets, bool payloads)
    {
        Write(FIELD);
        Write(Convert.ToString(info.number, CultureInfo.InvariantCulture));
        NewLine();
        Write(FIELDNAME);
        Write(info.name);
        NewLine();
        Write(FIELDPOSITIONS);
        Write(Convert.ToString(positions));
        NewLine();
        Write(FIELDOFFSETS);
        Write(Convert.ToString(offsets));
        NewLine();
        Write(FIELDPAYLOADS);
        Write(Convert.ToString(payloads));
        NewLine();
        Write(FIELDTERMCOUNT);
        Write(Convert.ToString(numTerms, CultureInfo.InvariantCulture));
        NewLine();
        this.positions = positions;
        this.offsets = offsets;
        this.payloads = payloads;
    }

    public override void StartTerm(BytesRef term, int freq)
    {
        Write(TERMTEXT);
        Write(term);
        NewLine();
        Write(TERMFREQ);
        Write(Convert.ToString(freq, CultureInfo.InvariantCulture));
        NewLine();
    }

    public override void AddPosition(int position, int startOffset, int endOffset, BytesRef payload)
    {
        if (Asserts.Enabled && !(positions || offsets))
            throw new InvalidOperationException("positions||offsets");
        if (positions)
        {
            Write(POSITION);
            Write(Convert.ToString(position, CultureInfo.InvariantCulture));
            NewLine();
            if (payloads)
            {
                Write(PAYLOAD);
                if (payload != null)
                {
                    if (Asserts.Enabled && !(payload.length > 0))
                        throw new InvalidOperationException("payload.length>0");
                    Write(payload);
                }

                NewLine();
            }
        }

        if (offsets)
        {
            Write(STARTOFFSET);
            Write(Convert.ToString(startOffset, CultureInfo.InvariantCulture));
            NewLine();
            Write(ENDOFFSET);
            Write(Convert.ToString(endOffset, CultureInfo.InvariantCulture));
            NewLine();
        }
    }

    public override void Finish(int numDocs)
    {
        if (numDocsWritten != numDocs)
        {
            throw new Exception("mergeVectors produced an invalid result: mergedDocs is " + numDocs + " but vec numDocs is " + numDocsWritten + " file=" + @out.ToString() + "; now aborting this merge to prevent index corruption");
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
        return scratch.Get().bytes.Length;
    }
}