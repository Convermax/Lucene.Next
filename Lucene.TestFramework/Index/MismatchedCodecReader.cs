using Lucene.Codecs;
using Lucene.Index;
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

namespace Lucene.Tests.Index;
public class MismatchedCodecReader : FilterCodecReader
{
    private readonly FieldInfos shuffled;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public MismatchedCodecReader(CodecReader @in, Random random) : base(@in)
    {
        shuffled = MismatchedLeafReader.ShuffleInfos(@in.GetFieldInfos(), random);
    }

    public override FieldInfos GetFieldInfos()
    {
        return shuffled;
    }

    public override CacheHelper GetCoreCacheHelper()
    {
        return @in.GetCoreCacheHelper();
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return @in.GetReaderCacheHelper();
    }

    public override StoredFieldsReader GetFieldsReader()
    {
        StoredFieldsReader @in = base.GetFieldsReader();
        if (@in == null)
        {
            return null;
        }

        return new MismatchedStoredFieldsReader(@in, shuffled);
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

        public override void Document(int docID, StoredFieldVisitor visitor)
        {
            @in.Document(docID, new MismatchedLeafReader.MismatchedVisitor(visitor, shuffled));
        }
    }

    public override DocValuesProducer GetDocValuesReader()
    {
        DocValuesProducer @in = base.GetDocValuesReader();
        if (@in == null)
        {
            return null;
        }

        return new MismatchedDocValuesProducer(@in, shuffled, base.GetFieldInfos());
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
            FieldInfo fi = shuffled.FieldInfo(field.name);
            if (Asserts.Enabled && !(fi != null && fi.number == field.number))
                throw new InvalidOperationException("fi!=null&&fi.number==field.number");
            return orig.FieldInfo(field.name);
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

    public override NormsProducer GetNormsReader()
    {
        NormsProducer @in = base.GetNormsReader();
        if (@in == null)
        {
            return null;
        }

        return new MismatchedNormsProducer(@in, shuffled, base.GetFieldInfos());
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
            FieldInfo fi = shuffled.FieldInfo(field.name);
            if (Asserts.Enabled && !(fi != null && fi.number == field.number))
                throw new InvalidOperationException("fi!=null&&fi.number==field.number");
            return orig.FieldInfo(field.name);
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