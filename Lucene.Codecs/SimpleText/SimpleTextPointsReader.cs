using System.Globalization;
using System.Text;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Codecs.SimpleText.SimpleTextPointsWriter;

namespace Lucene.Codecs.SimpleText;

internal class SimpleTextPointsReader : PointsReader
{
    private readonly IndexInput dataIn;
    internal readonly SegmentReadState readState;
    internal readonly Dictionary<string, SimpleTextBKDReader> readers = new Dictionary<string, SimpleTextBKDReader>();
    internal readonly BytesRefBuilder scratch = new BytesRefBuilder();
    public SimpleTextPointsReader(SegmentReadState readState)
    {
        // Initialize readers now:
        // Read index:
        Dictionary<string, long> fieldToFileOffset = new Dictionary<string, long>();
        string indexFileName = IndexFileNames.SegmentFileName(readState.segmentInfo.name, readState.segmentSuffix, SimpleTextPointsFormat.PointIndexExtension);
        using (ChecksumIndexInput @in = readState.directory.OpenChecksumInput(indexFileName))
        {
            ReadLine(@in);
            int count = ParseInt(FieldCount);
            for (int i = 0; i < count; i++)
            {
                ReadLine(@in);
                string fieldName = StripPrefix(FieldFpName);
                ReadLine(@in);
                long fp = ParseLong(FieldFp);
                fieldToFileOffset.Put(fieldName, fp);
            }

            SimpleTextUtil.CheckFooter(@in);
        }

        string fileName = IndexFileNames.SegmentFileName(readState.segmentInfo.name, readState.segmentSuffix, SimpleTextPointsFormat.PointExtension);
        dataIn = readState.directory.OpenInput(fileName, IOContext.Default);
        try
        {
            foreach (KeyValuePair<string, long> ent in fieldToFileOffset.EntrySet())
            {
                readers.Put(ent.GetKey(), InitReader(ent.GetValue()));
            }
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }

        this.readState = readState;
    }

    private SimpleTextBKDReader InitReader(long fp)
    {
        // NOTE: matches what writeIndex does in SimpleTextPointsWriter
        dataIn.Seek(fp);
        ReadLine(dataIn);
        int numDataDims = ParseInt(NumDataDims);
        ReadLine(dataIn);
        int numIndexDims = ParseInt(NumIndexDims);
        ReadLine(dataIn);
        int bytesPerDim = ParseInt(BytesPerDim);
        ReadLine(dataIn);
        int maxPointsInLeafNode = ParseInt(MaxLeafPoints);
        ReadLine(dataIn);
        int count = ParseInt(IndexCount);
        ReadLine(dataIn);
        if (Asserts.Enabled && !StartsWith(MinValue))
            throw new InvalidOperationException("StartsWith(MIN_VALUE)");
        BytesRef minValue = SimpleTextUtil.FromBytesRefString(StripPrefix(MinValue));
        if (Asserts.Enabled && !(minValue.length == numIndexDims * bytesPerDim))
            throw new InvalidOperationException("minValue.length==numIndexDims*bytesPerDim");
        ReadLine(dataIn);
        if (Asserts.Enabled && !StartsWith(MaxValue))
            throw new InvalidOperationException("StartsWith(MAX_VALUE)");
        BytesRef maxValue = SimpleTextUtil.FromBytesRefString(StripPrefix(MaxValue));
        if (Asserts.Enabled && !(maxValue.length == numIndexDims * bytesPerDim))
            throw new InvalidOperationException("maxValue.length==numIndexDims*bytesPerDim");
        ReadLine(dataIn);
        if (Asserts.Enabled && !StartsWith(PointCount))
            throw new InvalidOperationException("StartsWith(POINT_COUNT)");
        long pointCount = ParseLong(PointCount);
        ReadLine(dataIn);
        if (Asserts.Enabled && !StartsWith(DocCount))
            throw new InvalidOperationException("StartsWith(DOC_COUNT)");
        int docCount = ParseInt(DocCount);
        long[] leafBlockFPs = new long[count];
        for (int i = 0; i < count; i++)
        {
            ReadLine(dataIn);
            leafBlockFPs[i] = ParseLong(BlockFp);
        }

        ReadLine(dataIn);
        count = ParseInt(SplitCount);
        byte[] splitPackedValues;
        int bytesPerIndexEntry;
        if (numIndexDims == 1)
        {
            bytesPerIndexEntry = bytesPerDim;
        }
        else
        {
            bytesPerIndexEntry = 1 + bytesPerDim;
        }

        splitPackedValues = new byte[count * bytesPerIndexEntry];
        for (int i = 0; i < count; i++)
        {
            ReadLine(dataIn);
            int address = bytesPerIndexEntry * i;
            int splitDim = ParseInt(SplitDim);
            if (numIndexDims != 1)
            {
                splitPackedValues[address++] = (byte)splitDim;
            }

            ReadLine(dataIn);
            if (Asserts.Enabled && !StartsWith(SplitValue))
                throw new InvalidOperationException("StartsWith(SPLIT_VALUE)");
            BytesRef br = SimpleTextUtil.FromBytesRefString(StripPrefix(SplitValue));
            if (Asserts.Enabled && !(br.length == bytesPerDim))
                throw new InvalidOperationException("br.length==bytesPerDim");
            Array.Copy(br.bytes, br.offset, splitPackedValues, address, bytesPerDim);
        }

        return new SimpleTextBKDReader(dataIn, numDataDims, numIndexDims, maxPointsInLeafNode, bytesPerDim, leafBlockFPs, splitPackedValues, minValue.bytes, maxValue.bytes, pointCount, docCount);
    }

    private void ReadLine(IndexInput @in)
    {
        SimpleTextUtil.ReadLine(@in, scratch);
    }

    private bool StartsWith(BytesRef prefix)
    {
        return StringHelper.StartsWith(scratch.Get(), prefix);
    }

    private int ParseInt(BytesRef prefix)
    {
        if (Asserts.Enabled && !StartsWith(prefix))
            throw new InvalidOperationException("StartsWith(prefix)");
        return int.Parse(StripPrefix(prefix), CultureInfo.InvariantCulture);
    }

    private long ParseLong(BytesRef prefix)
    {
        if (Asserts.Enabled && !StartsWith(prefix))
            throw new InvalidOperationException("StartsWith(prefix)");
        return long.Parse(StripPrefix(prefix), CultureInfo.InvariantCulture);
    }

    private string StripPrefix(BytesRef prefix)
    {
        return Encoding.UTF8.GetString(scratch.Bytes(), prefix.length, scratch.Length() - prefix.length);
    }

    public override PointValues GetValues(string fieldName)
    {
        FieldInfo fieldInfo = readState.fieldInfos.FieldInfo(fieldName);
        if (fieldInfo == null)
        {
            throw new ArgumentException("field=\"" + fieldName + "\" is unrecognized");
        }

        if (fieldInfo.GetPointDimensionCount() == 0)
        {
            throw new ArgumentException("field=\"" + fieldName + "\" did not index points");
        }

        return readers.GetValueOrDefault(fieldName);
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        BytesRefBuilder scratch = new BytesRefBuilder();
        IndexInput clone = dataIn.Clone();
        clone.Seek(0);
        // checksum is fixed-width encoded with 20 bytes, plus 1 byte for newline (the space is included
        // in SimpleTextUtil.CHECKSUM):
        long footerStartPos = clone.Length() - (SimpleTextUtil.checksum.length + 21);
        ChecksumIndexInput input = new BufferedChecksumIndexInput(clone);
        while (true)
        {
            SimpleTextUtil.ReadLine(input, scratch);
            if (input.GetFilePointer() >= footerStartPos)
            {
                // Make sure we landed at precisely the right location:
                if (input.GetFilePointer() != footerStartPos)
                {
                    throw new CorruptIndexException("SimpleText failure: footer does not start at expected position current=" + input.GetFilePointer() + " vs expected=" + footerStartPos, input);
                }

                SimpleTextUtil.CheckFooter(input);
                break;
            }
        }
    }

    public override void Dispose()
    {
        dataIn.Dispose();
    }

    public override string ToString()
    {
        return "SimpleTextPointsReader(segment=" + readState.segmentInfo.name + " maxDoc=" + readState.segmentInfo.MaxDoc() + ")";
    }
}
