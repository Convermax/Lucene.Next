using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// A <see cref="Query"/> that matches documents that contain either a <see cref="Lucene.Documents.KnnFloatVectorField"/>, <c>Lucene.Documents.KnnByteVectorField</c> or a field that indexes norms or doc values.
/// </summary>
public class FieldExistsQuery : Query
{
    private readonly string field;
    /// <summary>
    /// Create a query that will match that have a value for the given <c>field</c>.
    /// </summary>
    public FieldExistsQuery(string field)
    {
        this.field = Objects.RequireNonNull(field);
    }

    /// <summary>
    /// Returns a <see cref="DocIdSetIterator"/> from the given field or null if the field doesn't exist in
    /// the reader or if the reader has no doc values for the field.
    /// </summary>
    public static DocIdSetIterator GetDocValuesDocIdSetIterator(string field, LeafReader reader)
    {
        FieldInfo fieldInfo = reader.FieldInfos.GetFieldInfo(field);
        DocIdSetIterator iterator;
        if (fieldInfo != null)
        {
            switch (fieldInfo.DocValuesType)
            {
                case DocValuesType.None:
                    iterator = null;
                    break;
                case DocValuesType.Numeric:
                    iterator = reader.GetNumericDocValues(field);
                    break;
                case DocValuesType.Binary:
                    iterator = reader.GetBinaryDocValues(field);
                    break;
                case DocValuesType.Sorted:
                    iterator = reader.GetSortedDocValues(field);
                    break;
                case DocValuesType.SortedNumeric:
                    iterator = reader.GetSortedNumericDocValues(field);
                    break;
                case DocValuesType.SortedSet:
                    iterator = reader.GetSortedSetDocValues(field);
                    break;
                default:
                    throw new InvalidOperationException();
            }

            return iterator;
        }

        return null;
    }

    public virtual string Field => this.field;

    public override string ToString(string field)
    {
        return "FieldExistsQuery [field=" + this.field + "]";
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            visitor.VisitLeaf(this);
        }
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && field.Equals(((FieldExistsQuery)other).field);
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int hash = ClassHash;
        hash = prime * hash + field.GetHashCode();
        return hash;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        IndexReader reader = indexSearcher.IndexReader;
        bool allReadersRewritable = true;
        foreach (LeafReaderContext context in reader.Leaves)
        {
            LeafReader leaf = context.Reader;
            FieldInfos fieldInfos = leaf.FieldInfos;
            FieldInfo fieldInfo = fieldInfos.GetFieldInfo(field);
            if (fieldInfo == null)
            {
                allReadersRewritable = false;
                break;
            }

            if (fieldInfo.HasNorms)
            {
                // the field indexes norms
                if (reader.GetDocCount(field) != reader.MaxDoc)
                {
                    allReadersRewritable = false;
                    break;
                }
            }
            else if (fieldInfo.VectorDimension != 0)
            {
                // the field indexes vectors
                if (GetVectorValuesSize(fieldInfo, leaf) != leaf.MaxDoc)
                {
                    allReadersRewritable = false;
                    break;
                }
            }
            else if (fieldInfo.DocValuesType != DocValuesType.None)
            {
                // the field indexes doc values or points
                // This optimization is possible due to LUCENE-9334 enforcing a field to always use the
                // same data structures (all or nothing).
                Terms terms = leaf.GetTerms(field);
                PointValues pointValues = leaf.GetPointValues(field);
                DocValuesSkipper docValuesSkipper = leaf.GetDocValuesSkipper(field);
                if ((terms == null || terms.DocCount != leaf.MaxDoc) && (pointValues == null || pointValues.DocCount != leaf.MaxDoc) && (docValuesSkipper == null || docValuesSkipper.DocCount != leaf.MaxDoc))
                {
                    allReadersRewritable = false;
                    break;
                }
            }
            else
            {
                throw new InvalidOperationException(BuildErrorMsg(fieldInfo));
            }
        }

        if (allReadersRewritable)
        {
            return MatchAllDocsQuery.Instance;
        }

        return base.Rewrite(indexSearcher);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousConstantScoreWeight(this, boost, this, scoreMode);
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
        {
            FieldInfos fieldInfos = context.Reader.FieldInfos;
            FieldInfo fieldInfo = fieldInfos.GetFieldInfo(this.pclass.field);
            DocIdSetIterator iterator = null;
            if (fieldInfo == null)
            {
                return null;
            }

            if (fieldInfo.HasNorms)
            {
                // the field indexes norms
                iterator = context.Reader.GetNormValues(this.pclass.field);
            }
            else if (fieldInfo.VectorDimension != 0)
            {
                // the field indexes vectors
                iterator = fieldInfo.VectorEncoding switch
                {
                    VectorEncoding.Byte => context.Reader.GetByteVectorValues(this.pclass.field).GetIterator(),
                    VectorEncoding.Float16 => context.Reader.GetFloat16VectorValues(this.pclass.field).GetIterator(),
                    VectorEncoding.Float32 => context.Reader.GetFloatVectorValues(this.pclass.field).GetIterator()
                };
            }
            else if (fieldInfo.DocValuesType != DocValuesType.None)
            {
                // the field indexes doc values
                switch (fieldInfo.DocValuesType)
                {
                    case DocValuesType.Numeric:
                        iterator = context.Reader.GetNumericDocValues(this.pclass.field);
                        break;
                    case DocValuesType.Binary:
                        iterator = context.Reader.GetBinaryDocValues(this.pclass.field);
                        break;
                    case DocValuesType.Sorted:
                        iterator = context.Reader.GetSortedDocValues(this.pclass.field);
                        break;
                    case DocValuesType.SortedNumeric:
                        iterator = context.Reader.GetSortedNumericDocValues(this.pclass.field);
                        break;
                    case DocValuesType.SortedSet:
                        iterator = context.Reader.GetSortedSetDocValues(this.pclass.field);
                        break;
                    case DocValuesType.None:
                    default:
                        throw new InvalidOperationException();
                }
            }
            else
            {
                throw new InvalidOperationException(this.pclass.BuildErrorMsg(fieldInfo));
            }

            if (iterator == null)
            {
                return null;
            }

            return ConstantScoreScorerSupplier.FromIterator(iterator, Score(), scoreMode, context.Reader.MaxDoc);
        }

        public override int Count(LeafReaderContext context)
        {
            LeafReader reader = context.Reader;
            FieldInfos fieldInfos = reader.FieldInfos;
            FieldInfo fieldInfo = fieldInfos.GetFieldInfo(this.pclass.field);
            if (fieldInfo == null)
            {
                return 0;
            }

            if (fieldInfo.HasNorms)
            {
                // the field indexes norms
                // If every field has a value then we can shortcut
                if (reader.GetDocCount(this.pclass.field) == reader.MaxDoc)
                {
                    return reader.NumDocs;
                }

                return base.Count(context);
            }

            int count = -1;
            if (fieldInfo.HasVectorValues)
            {
                // the field indexes vectors
                count = this.pclass.GetVectorValuesSize(fieldInfo, reader);
            }
            else if (fieldInfo.DocValuesType != DocValuesType.None)
            {
                // the field indexes doc values
                if (fieldInfo.DocValuesSkipIndexType != DocValuesSkipIndexType.None)
                {
                    DocValuesSkipper docValuesSkipper = reader.GetDocValuesSkipper(this.pclass.field);
                    count = docValuesSkipper == null ? 0 : docValuesSkipper.DocCount;
                }
                else if (reader.HasDeletions == false)
                {
                    // No deletions: we can use points or terms doc count as a proxy for doc values.
                    if (fieldInfo.PointDimensionCount > 0)
                    {
                        PointValues pointValues = reader.GetPointValues(this.pclass.field);
                        count = pointValues == null ? 0 : pointValues.DocCount;
                    }
                    else if (fieldInfo.IndexOptions != IndexOptions.None)
                    {
                        Terms terms = reader.GetTerms(this.pclass.field);
                        count = terms == null ? 0 : terms.DocCount;
                    }
                }
            }
            else
            {
                throw new InvalidOperationException(this.pclass.BuildErrorMsg(fieldInfo));
            }

            if (count == 0)
            {
                // One of the above cases shows the field is not present on this leaf
                return 0;
            }
            else if (count == reader.MaxDoc)
            {
                // All docs in the leaf (live or deleted) have the field. Return the count of live docs.
                return reader.NumDocs;
            }
            else if (count >= 0 && reader.HasDeletions == false)
            {
                // No deleted docs. The computed count can be trusted.
                return count;
            }

            // Some docs don't have the field and some docs are deleted.
            // Need to scan to get the correct intersection between field exists docs and live docs.
            return base.Count(context);
        }

        public override bool IsCacheable(LeafReaderContext context)
        {
            FieldInfos fieldInfos = context.Reader.FieldInfos;
            FieldInfo fieldInfo = fieldInfos.GetFieldInfo(this.pclass.field);
            if (fieldInfo != null && fieldInfo.DocValuesType != DocValuesType.None)
            {
                return DocValues.IsCacheable(context, this.pclass.field);
            }

            return true;
        }

        private readonly FieldExistsQuery pclass;
        private readonly ScoreMode scoreMode;
        public AnonymousConstantScoreWeight(Query query, float boost, FieldExistsQuery pclass, ScoreMode scoreMode) : base(query, boost)
        {
            this.pclass = pclass;
            this.scoreMode = scoreMode;
        }
    }

    private string BuildErrorMsg(FieldInfo fieldInfo)
    {
        return "FieldExistsQuery requires that the field indexes doc values, norms or vectors, but field '" + fieldInfo.Name + "' exists and indexes neither of these data structures";
    }

    private int GetVectorValuesSize(FieldInfo fi, LeafReader reader)
    {
        if (Asserts.Enabled && !fi.Name.Equals(field))
            throw new InvalidOperationException("fi.name.Equals(field)");
        return fi.VectorEncoding switch
        {
            VectorEncoding.Byte => ((Func<int>)(() =>
            {
                ByteVectorValues byteVectorValues = reader.GetByteVectorValues(field);
                if (Asserts.Enabled && !(byteVectorValues != null))
                    throw new InvalidOperationException("unexpected null byte vector values");
                return byteVectorValues.Count;
            }))(),
            VectorEncoding.Float16 => ((Func<int>)(() =>
            {
                Float16VectorValues float16VectorValues = reader.GetFloat16VectorValues(field);
                if (Asserts.Enabled && !(float16VectorValues != null))
                    throw new InvalidOperationException("unexpected null float vector values");
                return float16VectorValues.Count;
            }))(),
            VectorEncoding.Float32 => ((Func<int>)(() =>
            {
                FloatVectorValues floatVectorValues = reader.GetFloatVectorValues(field);
                if (Asserts.Enabled && !(floatVectorValues != null))
                    throw new InvalidOperationException("unexpected null float vector values");
                return floatVectorValues.Count;
            }))()
        };
    }
}
