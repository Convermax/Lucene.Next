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

namespace Lucene.Codecs.Perfield;
internal sealed class PerFieldMergeState
{
    /// <summary>
    /// Create a new MergeState from the given {@link MergeState} instance with restricted fields.
    /// </summary>
    /// <param name = "fields">The fields to keep in the new instance.</param>
    /// <returns>The new MergeState with restricted fields</returns>
    internal static MergeState RestrictFields(MergeState @in, ICollection<string> fields)
    {
        var fieldInfos = new FieldInfos[@in.fieldInfos.Length];
        for (int i = 0; i < @in.fieldInfos.Length; i++)
        {
            fieldInfos[i] = new FilterFieldInfos(@in.fieldInfos[i], fields);
        }

        var fieldsProducers = new FieldsProducer[@in.fieldsProducers.Length];
        for (int i = 0; i < @in.fieldsProducers.Length; i++)
        {
            fieldsProducers[i] = @in.fieldsProducers[i] == null ? null : new FilterFieldsProducer(@in.fieldsProducers[i], fields);
        }

        var mergeFieldInfos = new FilterFieldInfos(@in.mergeFieldInfos, fields);
        return new MergeState(@in.docMaps, @in.segmentInfo, mergeFieldInfos, @in.storedFieldsReaders, @in.termVectorsReaders, @in.normsProducers, @in.docValuesProducers, fieldInfos, @in.liveDocs, fieldsProducers, @in.pointsReaders, @in.knnVectorsReaders, @in.maxDocs, @in.infoStream, @in.intraMergeTaskExecutor, @in.needsIndexSort, @in.oneMerge);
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
                if (this.filteredNames.Contains(fi.name))
                {
                    this.filtered.Add(fi);
                    hasVectors |= fi.HasTermVectors();
                    hasPostings |= fi.GetIndexOptions() != IndexOptions.NONE;
                    hasProx |= fi.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
                    hasFreq |= fi.GetIndexOptions() != IndexOptions.DOCS;
                    hasOffsets |= fi.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
                    hasNorms |= fi.HasNorms();
                    hasDocValues |= fi.GetDocValuesType() != DocValuesType.NONE;
                    hasPayloads |= fi.HasPayloads();
                    hasPointValues |= (fi.GetPointDimensionCount() != 0);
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

        public override bool HasFreq()
        {
            return filteredHasFreq;
        }

        public override bool HasPostings()
        {
            return filteredHasPostings;
        }

        public override bool HasProx()
        {
            return filteredHasProx;
        }

        public override bool HasPayloads()
        {
            return filteredHasPayloads;
        }

        public override bool HasOffsets()
        {
            return filteredHasOffsets;
        }

        public override bool HasTermVectors()
        {
            return filteredHasVectors;
        }

        public override bool HasNorms()
        {
            return filteredHasNorms;
        }

        public override bool HasDocValues()
        {
            return filteredHasDocValues;
        }

        public override bool HasPointValues()
        {
            return filteredHasPointValues;
        }

        public override int Size()
        {
            return filtered.Count;
        }

        public override FieldInfo FieldInfo(string fieldName)
        {
            if (!filteredNames.Contains(fieldName))
            {
                // Throw IAE to be consistent with fieldInfo(int) which throws it as well on invalid numbers
                throw new ArgumentException("The field named '" + fieldName + "' is not accessible in the current " + "merge context, available ones are: " + filteredNames);
            }

            return base.FieldInfo(fieldName);
        }

        public override FieldInfo FieldInfo(int fieldNumber)
        {
            FieldInfo res = base.FieldInfo(fieldNumber);
            if (!filteredNames.Contains(res.name))
            {
                throw new ArgumentException("The field named '" + res.name + "' numbered '" + fieldNumber + "' is not " + "accessible in the current merge context, available ones are: " + filteredNames);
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

        public override Terms Terms(string field)
        {
            if (!filteredNames.Contains(field))
            {
                throw new ArgumentException("The field named '" + field + "' is not accessible in the current " + "merge context, available ones are: " + filtered);
            }

            return @in.Terms(field);
        }

        public override int Size()
        {
            return filtered.Count;
        }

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
