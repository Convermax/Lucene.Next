using Lucene.Codecs;
using Lucene.Index;

namespace Lucene.Tests.Index;

public class MismatchedCodecReader : FilterCodecReader
{
    private readonly FieldInfos shuffled;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public MismatchedCodecReader(CodecReader @in, Random random) : base(@in)
    {
        shuffled = MismatchedLeafReader.ShuffleInfos(@in.FieldInfos, random);
    }

    public override FieldInfos FieldInfos => shuffled;

    public override ICacheHelper CoreCacheHelper => @in.CoreCacheHelper;

    public override ICacheHelper ReaderCacheHelper => @in.ReaderCacheHelper;

    public override StoredFieldsReader FieldsReader
    {
        get
        {
            StoredFieldsReader @in = base.FieldsReader;
            if (@in == null)
            {
                return null;
            }

            return new MismatchedStoredFieldsReader(@in, shuffled);
        }
    }

    private class MismatchedStoredFieldsReader : StoredFieldsReader
    {
        private readonly StoredFieldsReader @in;
        private readonly FieldInfos shuffled;
        internal MismatchedStoredFieldsReader(StoredFieldsReader @in, FieldInfos shuffled)
        {
            this.@in = Objects.RequireNonNull(@in);
            this.shuffled = shuffled;
        }

        public override void Dispose()
        {
            @in.Dispose();
        }

        public override StoredFieldsReader Clone()
        {
            return new MismatchedStoredFieldsReader(@in.Clone(), shuffled);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            @in.CheckIntegrity(merge);
        }

        public override void VisitDocument(int docID, StoredFieldVisitor visitor)
        {
            @in.VisitDocument(docID, new MismatchedLeafReader.MismatchedVisitor(visitor, shuffled));
        }
    }

    public override DocValuesProducer DocValuesReader
    {
        get
        {
            DocValuesProducer @in = base.DocValuesReader;
            if (@in == null)
            {
                return null;
            }

            return new MismatchedDocValuesProducer(@in, shuffled, base.FieldInfos);
        }
    }

    private class MismatchedDocValuesProducer : DocValuesProducer
    {
        private readonly DocValuesProducer @in;
        private readonly FieldInfos shuffled;
        private readonly FieldInfos orig;
        internal MismatchedDocValuesProducer(DocValuesProducer @in, FieldInfos shuffled, FieldInfos orig)
        {
            this.@in = Objects.RequireNonNull(@in);
            this.shuffled = shuffled;
            this.orig = orig;
        }

        public override void Dispose()
        {
            @in.Dispose();
        }

        private FieldInfo RemapFieldInfo(FieldInfo field)
        {
            FieldInfo fi = shuffled.GetFieldInfo(field.Name);
            if (Asserts.Enabled && !(fi != null && fi.Number == field.Number))
                throw new InvalidOperationException("fi!=null&&fi.number==field.number");
            return orig.GetFieldInfo(field.Name);
        }

        public override NumericDocValues GetNumeric(FieldInfo field)
        {
            return @in.GetNumeric(RemapFieldInfo(field));
        }

        public override BinaryDocValues GetBinary(FieldInfo field)
        {
            return @in.GetBinary(RemapFieldInfo(field));
        }

        public override SortedDocValues GetSorted(FieldInfo field)
        {
            return @in.GetSorted(RemapFieldInfo(field));
        }

        public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
        {
            return @in.GetSortedNumeric(RemapFieldInfo(field));
        }

        public override SortedSetDocValues GetSortedSet(FieldInfo field)
        {
            return @in.GetSortedSet(RemapFieldInfo(field));
        }

        public override DocValuesSkipper GetSkipper(FieldInfo field)
        {
            return @in.GetSkipper(RemapFieldInfo(field));
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            @in.CheckIntegrity(merge);
        }
    }

    public override NormsProducer NormsReader
    {
        get
        {
            NormsProducer @in = base.NormsReader;
            if (@in == null)
            {
                return null;
            }

            return new MismatchedNormsProducer(@in, shuffled, base.FieldInfos);
        }
    }

    private class MismatchedNormsProducer : NormsProducer
    {
        private readonly NormsProducer @in;
        private readonly FieldInfos shuffled;
        private readonly FieldInfos orig;
        internal MismatchedNormsProducer(NormsProducer @in, FieldInfos shuffled, FieldInfos orig)
        {
            this.@in = Objects.RequireNonNull(@in);
            this.shuffled = shuffled;
            this.orig = orig;
        }

        public override void Dispose()
        {
            @in.Dispose();
        }

        private FieldInfo RemapFieldInfo(FieldInfo field)
        {
            FieldInfo fi = shuffled.GetFieldInfo(field.Name);
            if (Asserts.Enabled && !(fi != null && fi.Number == field.Number))
                throw new InvalidOperationException("fi!=null&&fi.number==field.number");
            return orig.GetFieldInfo(field.Name);
        }

        public override NumericDocValues GetNorms(FieldInfo field)
        {
            return @in.GetNorms(RemapFieldInfo(field));
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            @in.CheckIntegrity(merge);
        }
    }
}
