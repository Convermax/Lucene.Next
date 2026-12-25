using Lucene.Store;
using System.Globalization;
using System.Text;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.SimpleText;

/// <summary>
/// <para>
/// plaintext field infos format
/// </para>
/// <para>
/// <b>FOR RECREATIONAL USE ONLY</b>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SimpleTextFieldInfosFormat : FieldInfosFormat
{
    /// <summary>
    /// Extension of field infos
    /// </summary>
    internal static readonly string FieldInfosExtension = "inf";
    internal static readonly BytesRef Numfields = new BytesRef("number of fields ");
    internal static readonly BytesRef Name = new BytesRef("  name ");
    internal static readonly BytesRef number = new BytesRef("  number ");
    internal static readonly BytesRef Storetv = new BytesRef("  term vectors ");
    internal static readonly BytesRef Storetvpos = new BytesRef("  term vector positions ");
    internal static readonly BytesRef Storetvoff = new BytesRef("  term vector offsets ");
    internal static readonly BytesRef Payloads = new BytesRef("  payloads ");
    internal static readonly BytesRef Norms = new BytesRef("  norms ");
    internal static readonly BytesRef Docvalues = new BytesRef("  doc values ");
    internal static readonly BytesRef DocvaluesSkipIndex = new BytesRef("  doc values skip index");
    internal static readonly BytesRef DocvaluesGen = new BytesRef("  doc values gen ");
    internal static readonly BytesRef Indexoptions = new BytesRef("  index options ");
    internal static readonly BytesRef NumAtts = new BytesRef("  attributes ");
    internal static readonly BytesRef AttKey = new BytesRef("    key ");
    internal static readonly BytesRef AttValue = new BytesRef("    value ");
    internal static readonly BytesRef DataDimCount = new BytesRef("  data dimensional count ");
    internal static readonly BytesRef IndexDimCount = new BytesRef("  index dimensional count ");
    internal static readonly BytesRef DimNumBytes = new BytesRef("  dimensional num bytes ");
    internal static readonly BytesRef VectorNumDims = new BytesRef("  vector number of dimensions ");
    internal static readonly BytesRef vectorEncoding = new BytesRef("  vector encoding ");
    internal static readonly BytesRef VectorSimilarity = new BytesRef("  vector similarity ");
    internal static readonly BytesRef SoftDeletes = new BytesRef("  soft-deletes ");
    internal static readonly BytesRef Parent = new BytesRef("  parent ");
    public override FieldInfos Read(Directory directory, SegmentInfo segmentInfo, string segmentSuffix, IOContext iocontext)
    {
        string fileName = IndexFileNames.SegmentFileName(segmentInfo.name, segmentSuffix, FieldInfosExtension);
        BytesRefBuilder scratch = new BytesRefBuilder();
        using (ChecksumIndexInput input = directory.OpenChecksumInput(fileName))
        {
            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), Numfields))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),NUMFIELDS)");
            int size = int.Parse(ReadString(Numfields.length, scratch), CultureInfo.InvariantCulture);
            FieldInfo[] infos = new FieldInfo[size];
            for (int i = 0; i < size; i++)
            {
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), Name))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),NAME)");
                string name = ReadString(Name.length, scratch);
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), number))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),NUMBER)");
                int fieldNumber = int.Parse(ReadString(number.length, scratch), CultureInfo.InvariantCulture);
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), Indexoptions))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),INDEXOPTIONS)");
                string s = ReadString(Indexoptions.length, scratch);
                IndexOptions indexOptions = EnumUtils.ValueOf<IndexOptions>(s);
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), Storetv))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),STORETV)");
                bool storeTermVector = bool.Parse(ReadString(Storetv.length, scratch));
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), Payloads))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),PAYLOADS)");
                bool storePayloads = bool.Parse(ReadString(Payloads.length, scratch));
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), Norms))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),NORMS)");
                bool omitNorms = !bool.Parse(ReadString(Norms.length, scratch));
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), Docvalues))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),DOCVALUES)");
                string dvType = ReadString(Docvalues.length, scratch);
                DocValuesType docValuesType = DocValuesType(dvType);
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), DocvaluesSkipIndex))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),DOCVALUES_SKIP_INDEX)");
                DocValuesSkipIndexType docValueSkipper = DocValuesSkipIndexType(ReadString(DocvaluesSkipIndex.length, scratch));
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), DocvaluesGen))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),DOCVALUES_GEN)");
                long dvGen = long.Parse(ReadString(DocvaluesGen.length, scratch), CultureInfo.InvariantCulture);
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), NumAtts))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),NUM_ATTS)");
                int numAtts = int.Parse(ReadString(NumAtts.length, scratch), CultureInfo.InvariantCulture);
                Dictionary<string, string> atts = new Dictionary<string, string>();
                for (int j = 0; j < numAtts; j++)
                {
                    SimpleTextUtil.ReadLine(input, scratch);
                    if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), AttKey))
                        throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),ATT_KEY)");
                    string key = ReadString(AttKey.length, scratch);
                    SimpleTextUtil.ReadLine(input, scratch);
                    if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), AttValue))
                        throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),ATT_VALUE)");
                    string value = ReadString(AttValue.length, scratch);
                    atts.Put(key, value);
                }

                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), DataDimCount))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),DATA_DIM_COUNT)");
                int dimensionalCount = int.Parse(ReadString(DataDimCount.length, scratch), CultureInfo.InvariantCulture);
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), IndexDimCount))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),INDEX_DIM_COUNT)");
                int indexDimensionalCount = int.Parse(ReadString(IndexDimCount.length, scratch), CultureInfo.InvariantCulture);
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), DimNumBytes))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),DIM_NUM_BYTES)");
                int dimensionalNumBytes = int.Parse(ReadString(DimNumBytes.length, scratch), CultureInfo.InvariantCulture);
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), VectorNumDims))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),VECTOR_NUM_DIMS)");
                int vectorNumDimensions = int.Parse(ReadString(VectorNumDims.length, scratch), CultureInfo.InvariantCulture);
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SimpleTextFieldInfosFormat.vectorEncoding))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),VECTOR_ENCODING)");
                string encoding = ReadString(SimpleTextFieldInfosFormat.vectorEncoding.length, scratch);
                VectorEncoding vectorEncoding = VectorEncoding(encoding);
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), VectorSimilarity))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),VECTOR_SIMILARITY)");
                string scoreFunction = ReadString(VectorSimilarity.length, scratch);
                VectorSimilarityFunction vectorDistFunc = DistanceFunction(scoreFunction);
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SoftDeletes))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SOFT_DELETES)");
                bool isSoftDeletesField = bool.Parse(ReadString(SoftDeletes.length, scratch));
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), Parent))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),PARENT)");
                bool isParentField = bool.Parse(ReadString(Parent.length, scratch));
                infos[i] = new FieldInfo(name, fieldNumber, storeTermVector, omitNorms, storePayloads, indexOptions, docValuesType, docValueSkipper, dvGen, Collections.UnmodifiableMap(atts), dimensionalCount, indexDimensionalCount, dimensionalNumBytes, vectorNumDimensions, vectorEncoding, vectorDistFunc, isSoftDeletesField, isParentField);
            }

            SimpleTextUtil.CheckFooter(input);
            return new FieldInfos(infos);
        }
    }

    public virtual DocValuesType DocValuesType(string dvType)
    {
        return EnumUtils.ValueOf<DocValuesType>(dvType);
    }

    public virtual DocValuesSkipIndexType DocValuesSkipIndexType(string dvSkipIndexType)
    {
        return EnumUtils.ValueOf<DocValuesSkipIndexType>(dvSkipIndexType);
    }

    public virtual VectorEncoding VectorEncoding(string vectorEncoding)
    {
        return EnumUtils.ValueOf<VectorEncoding>(vectorEncoding);
    }

    public virtual VectorSimilarityFunction DistanceFunction(string scoreFunction)
    {
        return EnumUtils.ValueOf<VectorSimilarityFunction>(scoreFunction);
    }

    private string ReadString(int offset, BytesRefBuilder scratch)
    {
        return Encoding.UTF8.GetString(scratch.Bytes(), offset, scratch.Length() - offset);
    }

    public override void Write(Directory directory, SegmentInfo segmentInfo, string segmentSuffix, FieldInfos infos, IOContext context)
    {
        string fileName = IndexFileNames.SegmentFileName(segmentInfo.name, segmentSuffix, FieldInfosExtension);
        BytesRefBuilder scratch = new BytesRefBuilder();
        using (IndexOutput @out = directory.CreateOutput(fileName, context))
        {
            SimpleTextUtil.Write(@out, Numfields);
            SimpleTextUtil.Write(@out, Convert.ToString(infos.Size(), CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(@out);
            foreach (FieldInfo fi in infos)
            {
                SimpleTextUtil.Write(@out, Name);
                SimpleTextUtil.Write(@out, fi.name, scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, number);
                SimpleTextUtil.Write(@out, Convert.ToString(fi.number, CultureInfo.InvariantCulture), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, Indexoptions);
                IndexOptions indexOptions = fi.GetIndexOptions();
                if (Asserts.Enabled && !(indexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositions) || !fi.HasPayloads()))
                    throw new InvalidOperationException("indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS)||!fi.HasPayloads()");
                SimpleTextUtil.Write(@out, indexOptions.Name(), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, Storetv);
                SimpleTextUtil.Write(@out, JavaText.Format(fi.HasTermVectors()), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, Payloads);
                SimpleTextUtil.Write(@out, JavaText.Format(fi.HasPayloads()), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, Norms);
                SimpleTextUtil.Write(@out, JavaText.Format(!fi.OmitsNorms()), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, Docvalues);
                SimpleTextUtil.Write(@out, GetDocValuesType(fi.GetDocValuesType()), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, DocvaluesSkipIndex);
                SimpleTextUtil.Write(@out, GetDocValuesSkipIndexType(fi.DocValuesSkipIndexType()), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, DocvaluesGen);
                SimpleTextUtil.Write(@out, Convert.ToString(fi.GetDocValuesGen(), CultureInfo.InvariantCulture), scratch);
                SimpleTextUtil.WriteNewline(@out);
                IDictionary<string, string> atts = fi.Attributes();
                int numAtts = atts == null ? 0 : atts.Count;
                SimpleTextUtil.Write(@out, NumAtts);
                SimpleTextUtil.Write(@out, Convert.ToString(numAtts, CultureInfo.InvariantCulture), scratch);
                SimpleTextUtil.WriteNewline(@out);
                if (numAtts > 0)
                {
                    foreach (KeyValuePair<string, string> entry in atts.EntrySet())
                    {
                        SimpleTextUtil.Write(@out, AttKey);
                        SimpleTextUtil.Write(@out, entry.GetKey(), scratch);
                        SimpleTextUtil.WriteNewline(@out);
                        SimpleTextUtil.Write(@out, AttValue);
                        SimpleTextUtil.Write(@out, entry.GetValue(), scratch);
                        SimpleTextUtil.WriteNewline(@out);
                    }
                }

                SimpleTextUtil.Write(@out, DataDimCount);
                SimpleTextUtil.Write(@out, Convert.ToString(fi.GetPointDimensionCount(), CultureInfo.InvariantCulture), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, IndexDimCount);
                SimpleTextUtil.Write(@out, Convert.ToString(fi.GetPointIndexDimensionCount(), CultureInfo.InvariantCulture), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, DimNumBytes);
                SimpleTextUtil.Write(@out, Convert.ToString(fi.GetPointNumBytes(), CultureInfo.InvariantCulture), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, VectorNumDims);
                SimpleTextUtil.Write(@out, Convert.ToString(fi.GetVectorDimension(), CultureInfo.InvariantCulture), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, vectorEncoding);
                SimpleTextUtil.Write(@out, fi.GetVectorEncoding().Name(), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, VectorSimilarity);
                SimpleTextUtil.Write(@out, fi.GetVectorSimilarityFunction().Name(), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, SoftDeletes);
                SimpleTextUtil.Write(@out, JavaText.Format(fi.IsSoftDeletesField()), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, Parent);
                SimpleTextUtil.Write(@out, JavaText.Format(fi.IsParentField()), scratch);
                SimpleTextUtil.WriteNewline(@out);
            }

            SimpleTextUtil.WriteChecksum(@out, scratch);
        }
    }

    private static string GetDocValuesType(DocValuesType type)
    {
        return type.Name();
    }

    private static string GetDocValuesSkipIndexType(DocValuesSkipIndexType type)
    {
        return type.Name();
    }
}
