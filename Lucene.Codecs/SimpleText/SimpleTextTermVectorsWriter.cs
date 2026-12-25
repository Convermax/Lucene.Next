using Lucene.Store;
using System.Globalization;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.SimpleText;

/// <summary>
/// <para>
/// Writes plain-text term vectors.
/// </para>
/// <para>
/// <b>FOR RECREATIONAL USE ONLY</b>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SimpleTextTermVectorsWriter : TermVectorsWriter
{
    internal static readonly BytesRef End = new BytesRef("END");
    internal static readonly BytesRef Doc = new BytesRef("doc ");
    internal static readonly BytesRef Numfields = new BytesRef("  numfields ");
    internal static readonly BytesRef field = new BytesRef("  field ");
    internal static readonly BytesRef Fieldname = new BytesRef("    name ");
    internal static readonly BytesRef Fieldpositions = new BytesRef("    positions ");
    internal static readonly BytesRef Fieldoffsets = new BytesRef("    offsets   ");
    internal static readonly BytesRef Fieldpayloads = new BytesRef("    payloads  ");
    internal static readonly BytesRef Fieldtermcount = new BytesRef("    numterms ");
    internal static readonly BytesRef Termtext = new BytesRef("    term ");
    internal static readonly BytesRef Termfreq = new BytesRef("      freq ");
    internal static readonly BytesRef position = new BytesRef("      position ");
    internal static readonly BytesRef Payload = new BytesRef("        payload ");
    internal static readonly BytesRef Startoffset = new BytesRef("        startoffset ");
    internal static readonly BytesRef Endoffset = new BytesRef("        endoffset ");
    internal static readonly string VectorsExtension = "tvc";
    private IndexOutput @out;
    private int numDocsWritten = 0;
    private readonly BytesRefBuilder scratch = new BytesRefBuilder();
    private bool offsets;
    private bool positions;
    private bool payloads;
    public SimpleTextTermVectorsWriter(Directory directory, string segment, IOContext context)
    {
        try
        {
            @out = directory.CreateOutput(IndexFileNames.SegmentFileName(segment, "", VectorsExtension), context);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    public override void StartDocument(int numVectorFields)
    {
        Write(Doc);
        Write(Convert.ToString(numDocsWritten, CultureInfo.InvariantCulture));
        NewLine();
        Write(Numfields);
        Write(Convert.ToString(numVectorFields, CultureInfo.InvariantCulture));
        NewLine();
        numDocsWritten++;
    }

    public override void StartField(FieldInfo info, int numTerms, bool positions, bool offsets, bool payloads)
    {
        Write(field);
        Write(Convert.ToString(info.number, CultureInfo.InvariantCulture));
        NewLine();
        Write(Fieldname);
        Write(info.name);
        NewLine();
        Write(Fieldpositions);
        Write(JavaText.Format(positions));
        NewLine();
        Write(Fieldoffsets);
        Write(JavaText.Format(offsets));
        NewLine();
        Write(Fieldpayloads);
        Write(JavaText.Format(payloads));
        NewLine();
        Write(Fieldtermcount);
        Write(Convert.ToString(numTerms, CultureInfo.InvariantCulture));
        NewLine();
        this.positions = positions;
        this.offsets = offsets;
        this.payloads = payloads;
    }

    public override void StartTerm(BytesRef term, int freq)
    {
        Write(Termtext);
        Write(term);
        NewLine();
        Write(Termfreq);
        Write(Convert.ToString(freq, CultureInfo.InvariantCulture));
        NewLine();
    }

    public override void AddPosition(int position, int startOffset, int endOffset, BytesRef payload)
    {
        if (Asserts.Enabled && !(positions || offsets))
            throw new InvalidOperationException("positions||offsets");
        if (positions)
        {
            Write(SimpleTextTermVectorsWriter.position);
            Write(Convert.ToString(position, CultureInfo.InvariantCulture));
            NewLine();
            if (payloads)
            {
                Write(Payload);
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
            Write(Startoffset);
            Write(Convert.ToString(startOffset, CultureInfo.InvariantCulture));
            NewLine();
            Write(Endoffset);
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

    public override long RamBytesUsed()
    {
        return scratch.Get().bytes.Length;
    }
}
