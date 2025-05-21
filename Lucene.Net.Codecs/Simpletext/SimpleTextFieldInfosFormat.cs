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
public class SimpleTextFieldInfosFormat : FieldInfosFormat
{
    /// <summary>
    /// Extension of field infos
    /// </summary>
    internal static readonly string FIELD_INFOS_EXTENSION = "inf";
    internal static readonly BytesRef NUMFIELDS = new BytesRef("number of fields ");
    internal static readonly BytesRef NAME = new BytesRef("  name ");
    internal static readonly BytesRef NUMBER = new BytesRef("  number ");
    internal static readonly BytesRef STORETV = new BytesRef("  term vectors ");
    internal static readonly BytesRef STORETVPOS = new BytesRef("  term vector positions ");
    internal static readonly BytesRef STORETVOFF = new BytesRef("  term vector offsets ");
    internal static readonly BytesRef PAYLOADS = new BytesRef("  payloads ");
    internal static readonly BytesRef NORMS = new BytesRef("  norms ");
    internal static readonly BytesRef DOCVALUES = new BytesRef("  doc values ");
    internal static readonly BytesRef DOCVALUES_SKIP_INDEX = new BytesRef("  doc values skip index");
    internal static readonly BytesRef DOCVALUES_GEN = new BytesRef("  doc values gen ");
    internal static readonly BytesRef INDEXOPTIONS = new BytesRef("  index options ");
    internal static readonly BytesRef NUM_ATTS = new BytesRef("  attributes ");
    internal static readonly BytesRef ATT_KEY = new BytesRef("    key ");
    internal static readonly BytesRef ATT_VALUE = new BytesRef("    value ");
    internal static readonly BytesRef DATA_DIM_COUNT = new BytesRef("  data dimensional count ");
    internal static readonly BytesRef INDEX_DIM_COUNT = new BytesRef("  index dimensional count ");
    internal static readonly BytesRef DIM_NUM_BYTES = new BytesRef("  dimensional num bytes ");
    internal static readonly BytesRef VECTOR_NUM_DIMS = new BytesRef("  vector number of dimensions ");
    internal static readonly BytesRef VECTOR_ENCODING = new BytesRef("  vector encoding ");
    internal static readonly BytesRef VECTOR_SIMILARITY = new BytesRef("  vector similarity ");
    internal static readonly BytesRef SOFT_DELETES = new BytesRef("  soft-deletes ");
    internal static readonly BytesRef PARENT = new BytesRef("  parent ");
    public override FieldInfos Read(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo segmentInfo, string segmentSuffix, Org.Apache.Lucene.Store.IOContext iocontext)
    {
        string fileName = IndexFileNames.SegmentFileName(segmentInfo.name, segmentSuffix, FIELD_INFOS_EXTENSION);
        Org.Apache.Lucene.Store.ChecksumIndexInput input = directory.OpenChecksumInput(fileName);
        BytesRefBuilder scratch = new BytesRefBuilder();
        bool success = false;
        try
        {
            SimpleTextUtil.ReadLine(input, scratch);
            if (!(StringHelper.StartsWith(scratch.Get(), NUMFIELDS)))
                Debug.Fail("StringHelper.StartsWith(scratch.Get(),NUMFIELDS)");
            int size = int.Parse(ReadString(NUMFIELDS.length, scratch));
            FieldInfo[] infos = new FieldInfo[size];
            for (int i = 0; i < size; i++)
            {
                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), NAME)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),NAME)");
                string name = ReadString(NAME.length, scratch);
                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), NUMBER)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),NUMBER)");
                int fieldNumber = int.Parse(ReadString(NUMBER.length, scratch));
                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), INDEXOPTIONS)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),INDEXOPTIONS)");
                string s = ReadString(INDEXOPTIONS.length, scratch);
                IndexOptions indexOptions = IndexOptions.ValueOf(s);
                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), STORETV)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),STORETV)");
                bool storeTermVector = bool.Parse(ReadString(STORETV.length, scratch));
                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), PAYLOADS)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),PAYLOADS)");
                bool storePayloads = bool.Parse(ReadString(PAYLOADS.length, scratch));
                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), NORMS)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),NORMS)");
                bool omitNorms = !bool.Parse(ReadString(NORMS.length, scratch));
                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), DOCVALUES)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),DOCVALUES)");
                string dvType = ReadString(DOCVALUES.length, scratch);
                DocValuesType docValuesType = DocValuesType(dvType);
                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), DOCVALUES_SKIP_INDEX)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),DOCVALUES_SKIP_INDEX)");
                DocValuesSkipIndexType docValueSkipper = DocValuesSkipIndexType(ReadString(DOCVALUES_SKIP_INDEX.length, scratch));
                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), DOCVALUES_GEN)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),DOCVALUES_GEN)");
                long dvGen = long.Parse(ReadString(DOCVALUES_GEN.length, scratch));
                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), NUM_ATTS)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),NUM_ATTS)");
                int numAtts = int.Parse(ReadString(NUM_ATTS.length, scratch));
                Dictionary<string, string> atts = new Dictionary();
                for (int j = 0; j < numAtts; j++)
                {
                    SimpleTextUtil.ReadLine(input, scratch);
                    if (!(StringHelper.StartsWith(scratch.Get(), ATT_KEY)))
                        Debug.Fail("StringHelper.StartsWith(scratch.Get(),ATT_KEY)");
                    string key = ReadString(ATT_KEY.length, scratch);
                    SimpleTextUtil.ReadLine(input, scratch);
                    if (!(StringHelper.StartsWith(scratch.Get(), ATT_VALUE)))
                        Debug.Fail("StringHelper.StartsWith(scratch.Get(),ATT_VALUE)");
                    string value = ReadString(ATT_VALUE.length, scratch);
                    atts.Put(key, value);
                }

                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), DATA_DIM_COUNT)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),DATA_DIM_COUNT)");
                int dimensionalCount = int.Parse(ReadString(DATA_DIM_COUNT.length, scratch));
                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), INDEX_DIM_COUNT)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),INDEX_DIM_COUNT)");
                int indexDimensionalCount = int.Parse(ReadString(INDEX_DIM_COUNT.length, scratch));
                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), DIM_NUM_BYTES)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),DIM_NUM_BYTES)");
                int dimensionalNumBytes = int.Parse(ReadString(DIM_NUM_BYTES.length, scratch));
                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), VECTOR_NUM_DIMS)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),VECTOR_NUM_DIMS)");
                int vectorNumDimensions = int.Parse(ReadString(VECTOR_NUM_DIMS.length, scratch));
                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), VECTOR_ENCODING)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),VECTOR_ENCODING)");
                string encoding = ReadString(VECTOR_ENCODING.length, scratch);
                VectorEncoding vectorEncoding = VectorEncoding(encoding);
                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), VECTOR_SIMILARITY)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),VECTOR_SIMILARITY)");
                string scoreFunction = ReadString(VECTOR_SIMILARITY.length, scratch);
                VectorSimilarityFunction vectorDistFunc = DistanceFunction(scoreFunction);
                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), SOFT_DELETES)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),SOFT_DELETES)");
                bool isSoftDeletesField = bool.Parse(ReadString(SOFT_DELETES.length, scratch));
                SimpleTextUtil.ReadLine(input, scratch);
                if (!(StringHelper.StartsWith(scratch.Get(), PARENT)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),PARENT)");
                bool isParentField = bool.Parse(ReadString(PARENT.length, scratch));
                infos[i] = new FieldInfo(name, fieldNumber, storeTermVector, omitNorms, storePayloads, indexOptions, docValuesType, docValueSkipper, dvGen, Collections.UnmodifiableMap(atts), dimensionalCount, indexDimensionalCount, dimensionalNumBytes, vectorNumDimensions, vectorEncoding, vectorDistFunc, isSoftDeletesField, isParentField);
            }

            SimpleTextUtil.CheckFooter(input);
            FieldInfos fieldInfos = new FieldInfos(infos);
            success = true;
            return fieldInfos;
        }
        finally
        {
            if (success)
            {
                input.Dispose();
            }
            else
            {
                IOUtils.CloseWhileHandlingException(input);
            }
        }
    }

    public virtual DocValuesType DocValuesType(string dvType)
    {
        return DocValuesType.ValueOf(dvType);
    }

    public virtual DocValuesSkipIndexType DocValuesSkipIndexType(string dvSkipIndexType)
    {
        return DocValuesSkipIndexType.ValueOf(dvSkipIndexType);
    }

    public virtual VectorEncoding VectorEncoding(string vectorEncoding)
    {
        return VectorEncoding.ValueOf(vectorEncoding);
    }

    public virtual VectorSimilarityFunction DistanceFunction(string scoreFunction)
    {
        return VectorSimilarityFunction.ValueOf(scoreFunction);
    }

    private string ReadString(int offset, BytesRefBuilder scratch)
    {
        return new string (scratch.Bytes(), offset, scratch.Length() - offset, StandardCharsets.UTF_8);
    }

    public override void Write(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo segmentInfo, string segmentSuffix, FieldInfos infos, Org.Apache.Lucene.Store.IOContext context)
    {
        string fileName = IndexFileNames.SegmentFileName(segmentInfo.name, segmentSuffix, FIELD_INFOS_EXTENSION);
        Org.Apache.Lucene.Store.IndexOutput @out = directory.CreateOutput(fileName, context);
        BytesRefBuilder scratch = new BytesRefBuilder();
        bool success = false;
        try
        {
            SimpleTextUtil.Write(@out, NUMFIELDS);
            SimpleTextUtil.Write(@out, Convert.ToString(infos.Count), scratch);
            SimpleTextUtil.WriteNewline(@out);
            foreach (FieldInfo fi in infos)
            {
                SimpleTextUtil.Write(@out, NAME);
                SimpleTextUtil.Write(@out, fi.name, scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, NUMBER);
                SimpleTextUtil.Write(@out, Convert.ToString(fi.number), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, INDEXOPTIONS);
                IndexOptions indexOptions = fi.GetIndexOptions();
                if (!(indexOptions.CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0 || !fi.HasPayloads()))
                    Debug.Fail("indexOptions.CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS)>=0||!fi.HasPayloads()");
                SimpleTextUtil.Write(@out, indexOptions.ToString(), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, STORETV);
                SimpleTextUtil.Write(@out, Convert.ToString(fi.HasTermVectors()), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, PAYLOADS);
                SimpleTextUtil.Write(@out, Convert.ToString(fi.HasPayloads()), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, NORMS);
                SimpleTextUtil.Write(@out, Convert.ToString(!fi.OmitsNorms()), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, DOCVALUES);
                SimpleTextUtil.Write(@out, GetDocValuesType(fi.GetDocValuesType()), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, DOCVALUES_SKIP_INDEX);
                SimpleTextUtil.Write(@out, GetDocValuesSkipIndexType(fi.DocValuesSkipIndexType()), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, DOCVALUES_GEN);
                SimpleTextUtil.Write(@out, Convert.ToString(fi.GetDocValuesGen()), scratch);
                SimpleTextUtil.WriteNewline(@out);
                Dictionary<string, string> atts = fi.Attributes();
                int numAtts = atts == null ? 0 : atts.Count;
                SimpleTextUtil.Write(@out, NUM_ATTS);
                SimpleTextUtil.Write(@out, Convert.ToString(numAtts), scratch);
                SimpleTextUtil.WriteNewline(@out);
                if (numAtts > 0)
                {
                    foreach (KeyValuePair<string, string> entry in atts.EntrySet())
                    {
                        SimpleTextUtil.Write(@out, ATT_KEY);
                        SimpleTextUtil.Write(@out, entry.GetKey(), scratch);
                        SimpleTextUtil.WriteNewline(@out);
                        SimpleTextUtil.Write(@out, ATT_VALUE);
                        SimpleTextUtil.Write(@out, entry.GetValue(), scratch);
                        SimpleTextUtil.WriteNewline(@out);
                    }
                }

                SimpleTextUtil.Write(@out, DATA_DIM_COUNT);
                SimpleTextUtil.Write(@out, Convert.ToString(fi.GetPointDimensionCount()), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, INDEX_DIM_COUNT);
                SimpleTextUtil.Write(@out, Convert.ToString(fi.GetPointIndexDimensionCount()), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, DIM_NUM_BYTES);
                SimpleTextUtil.Write(@out, Convert.ToString(fi.GetPointNumBytes()), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, VECTOR_NUM_DIMS);
                SimpleTextUtil.Write(@out, Convert.ToString(fi.GetVectorDimension()), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, VECTOR_ENCODING);
                SimpleTextUtil.Write(@out, fi.GetVectorEncoding().Name(), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, VECTOR_SIMILARITY);
                SimpleTextUtil.Write(@out, fi.GetVectorSimilarityFunction().Name(), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, SOFT_DELETES);
                SimpleTextUtil.Write(@out, Convert.ToString(fi.IsSoftDeletesField()), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, PARENT);
                SimpleTextUtil.Write(@out, Convert.ToString(fi.IsParentField()), scratch);
                SimpleTextUtil.WriteNewline(@out);
            }

            SimpleTextUtil.WriteChecksum(@out, scratch);
            success = true;
        }
        finally
        {
            if (success)
            {
                @out.Dispose();
            }
            else
            {
                IOUtils.CloseWhileHandlingException(@out);
            }
        }
    }

    private static string GetDocValuesType(DocValuesType type)
    {
        return type.ToString();
    }

    private static string GetDocValuesSkipIndexType(DocValuesSkipIndexType type)
    {
        return type.ToString();
    }
}