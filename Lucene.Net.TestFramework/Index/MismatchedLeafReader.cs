using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Index;
public class MismatchedLeafReader : FilterLeafReader
{
    internal readonly FieldInfos shuffled;
    /// <summary>
    /// Creates a new reader which will renumber fields in {@code in}
    /// </summary>
    public MismatchedLeafReader(LeafReader @in, Random random) : base(@in)
    {
        shuffled = ShuffleInfos(@in.GetFieldInfos(), random);
    }

    public override FieldInfos GetFieldInfos()
    {
        return shuffled;
    }

    public override StoredFields StoredFields()
    {
        StoredFields inStoredFields = @in.StoredFields();
        return new AnonymousStoredFields(inStoredFields);
    }

    private sealed class AnonymousStoredFields : StoredFields
    {
        public override void Document(int docID, StoredFieldVisitor visitor)
        {
            inStoredFields.Document(docID, new MismatchedVisitor(visitor));
        }

        private readonly StoredFields inStoredFields;
        public AnonymousStoredFields(StoredFields inStoredFields)
        {
            this.inStoredFields = inStoredFields;
        }
    }

    public override CacheHelper GetCoreCacheHelper()
    {
        return @in.GetCoreCacheHelper();
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return @in.GetReaderCacheHelper();
    }

    public override void SearchNearestVectors(string field, float[] target, KnnCollector knnCollector, Bits acceptDocs)
    {
        @in.SearchNearestVectors(field, target, knnCollector, acceptDocs);
    }

    public override void SearchNearestVectors(string field, byte[] target, KnnCollector knnCollector, Bits acceptDocs)
    {
        @in.SearchNearestVectors(field, target, knnCollector, acceptDocs);
    }

    internal static FieldInfos ShuffleInfos(FieldInfos infos, Random random)
    {
        // first, shuffle the order
        IList<FieldInfo> shuffled = new List();
        foreach (FieldInfo info in infos)
        {
            shuffled.Add(info);
        }

        Collections.Shuffle(shuffled, random);
        // now renumber:
        for (int i = 0; i < shuffled.Count; i++)
        {
            FieldInfo oldInfo = shuffled[i];
            // TODO: should we introduce "gaps" too?
            FieldInfo newInfo = new FieldInfo(oldInfo.name, i, oldInfo.HasVectors(), oldInfo.OmitsNorms(), oldInfo.HasPayloads(), oldInfo.GetIndexOptions(), oldInfo.GetDocValuesType(), oldInfo.HasDocValuesSkipIndex(), oldInfo.GetDocValuesGen(), oldInfo.Attributes(), oldInfo.GetPointDimensionCount(), oldInfo.GetPointIndexDimensionCount(), oldInfo.GetPointNumBytes(), oldInfo.GetVectorDimension(), oldInfo.GetVectorEncoding(), oldInfo.GetVectorSimilarityFunction(), oldInfo.IsSoftDeletesField(), oldInfo.IsParentField());
            shuffled[i] = newInfo;
        }

        return new FieldInfos(shuffled.ToArray(new FieldInfo[shuffled.Count]));
    }

    // no other "user-accessible" codec apis do this?
    internal class MismatchedVisitor : StoredFieldVisitor
    {
        internal readonly StoredFieldVisitor @in;
        internal MismatchedVisitor(StoredFieldVisitor @in)
        {
            this.@in = @in;
        }

        public override void BinaryField(FieldInfo fieldInfo, byte[] value)
        {
            @in.BinaryField(Renumber(fieldInfo), value);
        }

        public override void StringField(FieldInfo fieldInfo, string value)
        {
            @in.StringField(Renumber(fieldInfo), Objects.RequireNonNull(value, "String value should not be null"));
        }

        public override void IntField(FieldInfo fieldInfo, int value)
        {
            @in.IntField(Renumber(fieldInfo), value);
        }

        public override void LongField(FieldInfo fieldInfo, long value)
        {
            @in.LongField(Renumber(fieldInfo), value);
        }

        public override void FloatField(FieldInfo fieldInfo, float value)
        {
            @in.FloatField(Renumber(fieldInfo), value);
        }

        public override void DoubleField(FieldInfo fieldInfo, double value)
        {
            @in.DoubleField(Renumber(fieldInfo), value);
        }

        public override Status NeedsField(FieldInfo fieldInfo)
        {
            return @in.NeedsField(Renumber(fieldInfo));
        }

        internal virtual FieldInfo Renumber(FieldInfo original)
        {
            FieldInfo renumbered = this.pclass.shuffled.FieldInfo(original.name);
            if (renumbered == null)
            {
                throw new InvalidOperationException("stored fields sending bogus infos!");
            }

            return renumbered;
        }

        private readonly MismatchedLeafReader pclass;
    }
}