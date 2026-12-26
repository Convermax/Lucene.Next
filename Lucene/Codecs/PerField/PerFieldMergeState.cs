using Lucene.Index;

namespace Lucene.Codecs.PerField;

/// <summary>
/// Utility class creating a new <see cref="MergeState"/> to be restricted to a set of fields.
/// </summary>
internal sealed class PerFieldMergeState
{
    /// <summary>
    /// Create a new MergeState from the given <see cref="MergeState"/> instance with restricted fields.
    /// </summary>
    /// <param name="fields">The fields to keep in the new instance.</param>
    /// <returns>The new MergeState with restricted fields</returns>
    internal static MergeState RestrictFields(MergeState @in, ICollection<string> fields)
    {
        var fieldInfos = new FieldInfos[@in.FieldInfos.Length];
        for (int i = 0; i < @in.FieldInfos.Length; i++)
        {
            fieldInfos[i] = new FilterFieldInfos(@in.FieldInfos[i], fields);
        }

        var fieldsProducers = new FieldsProducer[@in.FieldsProducers.Length];
        for (int i = 0; i < @in.FieldsProducers.Length; i++)
        {
            fieldsProducers[i] = @in.FieldsProducers[i] == null ? null : new FilterFieldsProducer(@in.FieldsProducers[i], fields);
        }

        var mergeFieldInfos = new FilterFieldInfos(@in.MergeFieldInfos, fields);
        return new MergeState(@in.DocMaps, @in.SegmentInfo, mergeFieldInfos, @in.StoredFieldsReaders, @in.TermVectorsReaders, @in.NormsProducers, @in.DocValuesProducers, fieldInfos, @in.LiveDocs, fieldsProducers, @in.PointsReaders, @in.KnnVectorsReaders, @in.MaxDocs, @in.InfoStream, @in.IntraMergeTaskScheduler, @in.NeedsIndexSort, @in.OneMerge);
    }

    private class FilterFieldInfos : FieldInfos
    {
        private readonly HashSet<string> filteredNames;
        private readonly IList<FieldInfo> filtered;
        // Copy of the private fields from FieldInfos
        // Renamed so as to be less confusing about which fields we're referring to
        private readonly bool filteredHasVectors;
        private readonly bool filteredHasPostings;
        private readonly bool filteredHasProx;
        private readonly bool filteredHasPayloads;
        private readonly bool filteredHasOffsets;
        private readonly bool filteredHasFreq;
        private readonly bool filteredHasNorms;
        private readonly bool filteredHasDocValues;
        private readonly bool filteredHasPointValues;
        internal FilterFieldInfos(FieldInfos src, ICollection<string> filterFields) : base(ToArray(src))
        {
            bool hasVectors = false;
            bool hasPostings = false;
            bool hasProx = false;
            bool hasPayloads = false;
            bool hasOffsets = false;
            bool hasFreq = false;
            bool hasNorms = false;
            bool hasDocValues = false;
            bool hasPointValues = false;
            this.filteredNames = new HashSet<string>(filterFields);
            this.filtered = new List<FieldInfo>(filterFields.Count);
            foreach (FieldInfo fi in src)
            {
                if (this.filteredNames.Contains(fi.Name))
                {
                    this.filtered.Add(fi);
                    hasVectors |= fi.HasTermVectors;
                    hasPostings |= fi.IndexOptions != IndexOptions.None;
                    hasProx |= fi.IndexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositions);
                    hasFreq |= fi.IndexOptions != IndexOptions.Docs;
                    hasOffsets |= fi.IndexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositionsAndOffsets);
                    hasNorms |= fi.HasNorms;
                    hasDocValues |= fi.DocValuesType != DocValuesType.None;
                    hasPayloads |= fi.HasPayloads;
                    hasPointValues |= (fi.PointDimensionCount != 0);
                }
            }

            this.filteredHasVectors = hasVectors;
            this.filteredHasPostings = hasPostings;
            this.filteredHasProx = hasProx;
            this.filteredHasPayloads = hasPayloads;
            this.filteredHasOffsets = hasOffsets;
            this.filteredHasFreq = hasFreq;
            this.filteredHasNorms = hasNorms;
            this.filteredHasDocValues = hasDocValues;
            this.filteredHasPointValues = hasPointValues;
        }

        private static FieldInfo[] ToArray(FieldInfos src)
        {
            FieldInfo[] res = new FieldInfo[src.Count()];
            int i = 0;
            foreach (FieldInfo fi in src)
            {
                res[i++] = fi;
            }

            return res;
        }

        public override IEnumerator<FieldInfo> GetEnumerator()
        {
            return filtered.GetEnumerator();
        }

        public override bool HasFreq => filteredHasFreq;

        public override bool HasPostings => filteredHasPostings;

        public override bool HasProx => filteredHasProx;

        public override bool HasPayloads => filteredHasPayloads;

        public override bool HasOffsets => filteredHasOffsets;

        public override bool HasTermVectors => filteredHasVectors;

        public override bool HasNorms => filteredHasNorms;

        public override bool HasDocValues => filteredHasDocValues;

        public override bool HasPointValues => filteredHasPointValues;

        public override int Count => filtered.Count;

        public override FieldInfo GetFieldInfo(string fieldName)
        {
            if (!filteredNames.Contains(fieldName))
            {
                // Throw IAE to be consistent with fieldInfo(int) which throws it as well on invalid numbers
                throw new ArgumentException("The field named '" + fieldName + "' is not accessible in the current " + "merge context, available ones are: " + JavaText.Format(filteredNames));
            }

            return base.GetFieldInfo(fieldName);
        }

        public override FieldInfo GetFieldInfo(int fieldNumber)
        {
            FieldInfo res = base.GetFieldInfo(fieldNumber);
            if (!filteredNames.Contains(res.Name))
            {
                throw new ArgumentException("The field named '" + res.Name + "' numbered '" + fieldNumber + "' is not " + "accessible in the current merge context, available ones are: " + JavaText.Format(filteredNames));
            }

            return res;
        }
    }

    private class FilterFieldsProducer : FieldsProducer
    {
        private readonly FieldsProducer @in;
        private readonly HashSet<string> filteredNames;
        private readonly IList<string> filtered;
        internal FilterFieldsProducer(FieldsProducer @in, ICollection<string> filterFields)
        {
            this.@in = @in;
            this.filteredNames = new HashSet<string>(filterFields);
            this.filtered = new List<string>(filterFields);
        }

        public override IEnumerator<string> GetEnumerator()
        {
            return filtered.GetEnumerator();
        }

        public override Terms GetTerms(string field)
        {
            if (!filteredNames.Contains(field))
            {
                throw new ArgumentException("The field named '" + field + "' is not accessible in the current " + "merge context, available ones are: " + JavaText.Format(filtered));
            }

            return @in.GetTerms(field);
        }

        public override int Count => filtered.Count;

        public override void Dispose()
        {
            @in.Dispose();
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            @in.CheckIntegrity(merge);
        }
    }
}
