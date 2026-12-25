using Lucene.Store;
using System.Globalization;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Bkd;
using static Lucene.Index.PointValues;

namespace Lucene.Codecs.SimpleText;

internal class SimpleTextPointsWriter : PointsWriter
{
    public static readonly BytesRef NumDataDims = new BytesRef("num data dims ");
    public static readonly BytesRef NumIndexDims = new BytesRef("num index dims ");
    public static readonly BytesRef BytesPerDim = new BytesRef("bytes per dim ");
    public static readonly BytesRef MaxLeafPoints = new BytesRef("max leaf points ");
    public static readonly BytesRef IndexCount = new BytesRef("index count ");
    public static readonly BytesRef BlockCount = new BytesRef("block count ");
    public static readonly BytesRef BlockDocId = new BytesRef("  doc ");
    public static readonly BytesRef BlockFp = new BytesRef("  block fp ");
    public static readonly BytesRef BlockValue = new BytesRef("  block value ");
    public static readonly BytesRef SplitCount = new BytesRef("split count ");
    public static readonly BytesRef SplitDim = new BytesRef("  split dim ");
    public static readonly BytesRef SplitValue = new BytesRef("  split value ");
    public static readonly BytesRef FieldCount = new BytesRef("field count ");
    public static readonly BytesRef FieldFpName = new BytesRef("  field fp name ");
    public static readonly BytesRef FieldFp = new BytesRef("  field fp ");
    public static readonly BytesRef MinValue = new BytesRef("min value ");
    public static readonly BytesRef MaxValue = new BytesRef("max value ");
    public static readonly BytesRef PointCount = new BytesRef("point count ");
    public static readonly BytesRef DocCount = new BytesRef("doc count ");
    public static readonly BytesRef End = new BytesRef("END");
    private IndexOutput dataOut;
    internal readonly BytesRefBuilder scratch = new BytesRefBuilder();
    internal readonly SegmentWriteState writeState;
    internal readonly Dictionary<string, long> indexFPs = new Dictionary<string, long>();
    public SimpleTextPointsWriter(SegmentWriteState writeState)
    {
        string fileName = IndexFileNames.SegmentFileName(writeState.segmentInfo.name, writeState.segmentSuffix, SimpleTextPointsFormat.PointExtension);
        dataOut = writeState.directory.CreateOutput(fileName, writeState.context);
        this.writeState = writeState;
    }

    public override void WriteField(FieldInfo fieldInfo, PointsReader reader)
    {
        PointValues.IPointTree values = reader.GetValues(fieldInfo.name).GetPointTree();
        BKDConfig config = new BKDConfig(fieldInfo.GetPointDimensionCount(), fieldInfo.GetPointIndexDimensionCount(), fieldInfo.GetPointNumBytes(), BKDConfig.DefaultMaxPointsInLeafNode);
        // We use our own fork of the BKDWriter to customize how it writes the index and blocks to disk:
        using (SimpleTextBKDWriter writer = new SimpleTextBKDWriter(writeState.segmentInfo.MaxDoc(), writeState.directory, writeState.segmentInfo.name, config, SimpleTextBKDWriter.DefaultMaxMbSortInHeap, values.Size()))
        {
            values.VisitDocValues(new AnonymousIntersectVisitor(writer));
            // We could have 0 points on merge since all docs with points may be deleted:
            if (writer.GetPointCount() > 0)
            {
                indexFPs.Put(fieldInfo.name, writer.Finish(dataOut));
            }
        }
    }

    private sealed class AnonymousIntersectVisitor : PointValues.IntersectVisitor
    {
        private SimpleTextBKDWriter writer;

        public AnonymousIntersectVisitor(SimpleTextBKDWriter writer)
        {
            this.writer = writer;
        }

        public override void Visit(int docID)
        {
            throw new InvalidOperationException();
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            writer.Add(packedValue, docID);
        }

        public override PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CellCrossesQuery;
        }
    }

    public override void Finish()
    {
        SimpleTextUtil.Write(dataOut, End);
        SimpleTextUtil.WriteNewline(dataOut);
        SimpleTextUtil.WriteChecksum(dataOut, scratch);
    }

    public override void Dispose()
    {
        if (dataOut != null)
        {
            dataOut.Dispose();
            dataOut = null;
            // Write index file
            string fileName = IndexFileNames.SegmentFileName(writeState.segmentInfo.name, writeState.segmentSuffix, SimpleTextPointsFormat.PointIndexExtension);
            using (IndexOutput indexOut = writeState.directory.CreateOutput(fileName, writeState.context))
            {
                int count = indexFPs.Count;
                Write(indexOut, FieldCount);
                Write(indexOut, Convert.ToString(count, CultureInfo.InvariantCulture));
                Newline(indexOut);
                foreach (KeyValuePair<string, long> ent in indexFPs.EntrySet())
                {
                    Write(indexOut, FieldFpName);
                    Write(indexOut, ent.GetKey());
                    Newline(indexOut);
                    Write(indexOut, FieldFp);
                    Write(indexOut, Convert.ToString(ent.GetValue(), CultureInfo.InvariantCulture));
                    Newline(indexOut);
                }

                SimpleTextUtil.WriteChecksum(indexOut, scratch);
            }
        }
    }

    private void Write(IndexOutput @out, string s)
    {
        SimpleTextUtil.Write(@out, s, scratch);
    }

    private void Write(IndexOutput @out, BytesRef b)
    {
        SimpleTextUtil.Write(@out, b);
    }

    private void Newline(IndexOutput @out)
    {
        SimpleTextUtil.WriteNewline(@out);
    }
}
