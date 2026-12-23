using Lucene.Codecs;
using Lucene.Index;
using static Lucene.Index.PointValues;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Bkd;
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
internal class SimpleTextPointsWriter : PointsWriter
{
    public static readonly BytesRef NUM_DATA_DIMS = new BytesRef("num data dims ");
    public static readonly BytesRef NUM_INDEX_DIMS = new BytesRef("num index dims ");
    public static readonly BytesRef BYTES_PER_DIM = new BytesRef("bytes per dim ");
    public static readonly BytesRef MAX_LEAF_POINTS = new BytesRef("max leaf points ");
    public static readonly BytesRef INDEX_COUNT = new BytesRef("index count ");
    public static readonly BytesRef BLOCK_COUNT = new BytesRef("block count ");
    public static readonly BytesRef BLOCK_DOC_ID = new BytesRef("  doc ");
    public static readonly BytesRef BLOCK_FP = new BytesRef("  block fp ");
    public static readonly BytesRef BLOCK_VALUE = new BytesRef("  block value ");
    public static readonly BytesRef SPLIT_COUNT = new BytesRef("split count ");
    public static readonly BytesRef SPLIT_DIM = new BytesRef("  split dim ");
    public static readonly BytesRef SPLIT_VALUE = new BytesRef("  split value ");
    public static readonly BytesRef FIELD_COUNT = new BytesRef("field count ");
    public static readonly BytesRef FIELD_FP_NAME = new BytesRef("  field fp name ");
    public static readonly BytesRef FIELD_FP = new BytesRef("  field fp ");
    public static readonly BytesRef MIN_VALUE = new BytesRef("min value ");
    public static readonly BytesRef MAX_VALUE = new BytesRef("max value ");
    public static readonly BytesRef POINT_COUNT = new BytesRef("point count ");
    public static readonly BytesRef DOC_COUNT = new BytesRef("doc count ");
    public static readonly BytesRef END = new BytesRef("END");
    private Lucene.Store.IndexOutput dataOut;
    internal readonly BytesRefBuilder scratch = new BytesRefBuilder();
    internal readonly SegmentWriteState writeState;
    internal readonly Dictionary<string, long> indexFPs = new Dictionary<string, long>();
    public SimpleTextPointsWriter(SegmentWriteState writeState)
    {
        string fileName = IndexFileNames.SegmentFileName(writeState.segmentInfo.name, writeState.segmentSuffix, SimpleTextPointsFormat.POINT_EXTENSION);
        dataOut = writeState.directory.CreateOutput(fileName, writeState.context);
        this.writeState = writeState;
    }

    public override void WriteField(FieldInfo fieldInfo, PointsReader reader)
    {
        PointValues.PointTree values = reader.GetValues(fieldInfo.name).GetPointTree();
        BKDConfig config = new BKDConfig(fieldInfo.GetPointDimensionCount(), fieldInfo.GetPointIndexDimensionCount(), fieldInfo.GetPointNumBytes(), BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE);
        // We use our own fork of the BKDWriter to customize how it writes the index and blocks to disk:
        using (SimpleTextBKDWriter writer = new SimpleTextBKDWriter(writeState.segmentInfo.MaxDoc(), writeState.directory, writeState.segmentInfo.name, config, SimpleTextBKDWriter.DEFAULT_MAX_MB_SORT_IN_HEAP, values.Size()))
        {
            values.VisitDocValues(new AnonymousLuceneIndexPointValuesIntersectVisitor(writer));
            // We could have 0 points on merge since all docs with points may be deleted:
            if (writer.GetPointCount() > 0)
            {
                indexFPs.Put(fieldInfo.name, writer.Finish(dataOut));
            }
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor : Lucene.Index.PointValues.IntersectVisitor
    {
        private SimpleTextBKDWriter writer;

        public AnonymousLuceneIndexPointValuesIntersectVisitor(SimpleTextBKDWriter writer)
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

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_CROSSES_QUERY;
        }
    }

    public override void Finish()
    {
        SimpleTextUtil.Write(dataOut, END);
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
            string fileName = IndexFileNames.SegmentFileName(writeState.segmentInfo.name, writeState.segmentSuffix, SimpleTextPointsFormat.POINT_INDEX_EXTENSION);
            using (Lucene.Store.IndexOutput indexOut = writeState.directory.CreateOutput(fileName, writeState.context))
            {
                int count = indexFPs.Count;
                Write(indexOut, FIELD_COUNT);
                Write(indexOut, Convert.ToString(count, CultureInfo.InvariantCulture));
                Newline(indexOut);
                foreach (KeyValuePair<string, long> ent in indexFPs.EntrySet())
                {
                    Write(indexOut, FIELD_FP_NAME);
                    Write(indexOut, ent.GetKey());
                    Newline(indexOut);
                    Write(indexOut, FIELD_FP);
                    Write(indexOut, Convert.ToString(ent.GetValue(), CultureInfo.InvariantCulture));
                    Newline(indexOut);
                }

                SimpleTextUtil.WriteChecksum(indexOut, scratch);
            }
        }
    }

    private void Write(Lucene.Store.IndexOutput @out, string s)
    {
        SimpleTextUtil.Write(@out, s, scratch);
    }

    private void Write(Lucene.Store.IndexOutput @out, BytesRef b)
    {
        SimpleTextUtil.Write(@out, b);
    }

    private void Newline(Lucene.Store.IndexOutput @out)
    {
        SimpleTextUtil.WriteNewline(@out);
    }
}