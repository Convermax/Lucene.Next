using Lucene.Document;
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

namespace Lucene.Search;
public class FieldExistsQuery : Query
{
    private readonly string field;
    /// <summary>
    /// Create a query that will match that have a value for the given {@code field}.
    /// </summary>
    public FieldExistsQuery(string field)
    {
        this.field = Objects.RequireNonNull(field);
    }

    /// <summary>
    /// Returns a {@link DocIdSetIterator} from the given field or null if the field doesn't exist in
    /// the reader or if the reader has no doc values for the field.
    /// </summary>
    public static DocIdSetIterator GetDocValuesDocIdSetIterator(string field, LeafReader reader)
    {
        FieldInfo fieldInfo = reader.GetFieldInfos().FieldInfo(field);
        DocIdSetIterator iterator;
        if (fieldInfo != null)
        {
            switch (fieldInfo.GetDocValuesType())
            {
                case DocValuesType.NONE:
                    iterator = null;
                    break;
                case DocValuesType.NUMERIC:
                    iterator = reader.GetNumericDocValues(field);
                    break;
                case DocValuesType.BINARY:
                    iterator = reader.GetBinaryDocValues(field);
                    break;
                case DocValuesType.SORTED:
                    iterator = reader.GetSortedDocValues(field);
                    break;
                case DocValuesType.SORTED_NUMERIC:
                    iterator = reader.GetSortedNumericDocValues(field);
                    break;
                case DocValuesType.SORTED_SET:
                    iterator = reader.GetSortedSetDocValues(field);
                    break;
                default:
                    throw new InvalidOperationException();
                    break;
            }

            return iterator;
        }

        return null;
    }

    public virtual string GetField()
    {
        return field;
    }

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
        return SameClassAs(other) && field.Equals(((FieldExistsQuery)(other)).field);
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int hash = ClassHash();
        hash = prime * hash + field.GetHashCode();
        return hash;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        IndexReader reader = indexSearcher.GetIndexReader();
        bool allReadersRewritable = true;
        foreach (LeafReaderContext context in reader.Leaves())
        {
            LeafReader leaf = context.Reader();
            FieldInfos fieldInfos = leaf.GetFieldInfos();
            FieldInfo fieldInfo = fieldInfos.FieldInfo(field);
            if (fieldInfo == null)
            {
                allReadersRewritable = false;
                break;
            }

            if (fieldInfo.HasNorms())
            {
                // the field indexes norms
                if (reader.GetDocCount(field) != reader.MaxDoc())
                {
                    allReadersRewritable = false;
                    break;
                }
            }
            else if (fieldInfo.GetVectorDimension() != 0)
            {
                // the field indexes vectors
                if (GetVectorValuesSize(fieldInfo, leaf) != leaf.MaxDoc())
                {
                    allReadersRewritable = false;
                    break;
                }
            }
            else if (fieldInfo.GetDocValuesType() != DocValuesType.NONE)
            {
                // the field indexes doc values or points
                // This optimization is possible due to LUCENE-9334 enforcing a field to always use the
                // same data structures (all or nothing).
                Terms terms = leaf.Terms(field);
                PointValues pointValues = leaf.GetPointValues(field);
                DocValuesSkipper docValuesSkipper = leaf.GetDocValuesSkipper(field);
                if ((terms == null || terms.GetDocCount() != leaf.MaxDoc()) && (pointValues == null || pointValues.GetDocCount() != leaf.MaxDoc()) && (docValuesSkipper == null || docValuesSkipper.DocCount() != leaf.MaxDoc()))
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
            return MatchAllDocsQuery.INSTANCE;
        }

        return base.Rewrite(indexSearcher);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousConstantScoreWeight(this, boost, this, scoreMode);
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            FieldInfos fieldInfos = context.Reader().GetFieldInfos();
            FieldInfo fieldInfo = fieldInfos.FieldInfo(this.pclass.field);
            DocIdSetIterator iterator = null;
            if (fieldInfo == null)
            {
                return null;
            }

            if (fieldInfo.HasNorms())
            {
                // the field indexes norms
                iterator = context.Reader().GetNormValues(this.pclass.field);
            }
            else if (fieldInfo.GetVectorDimension() != 0)
            {
                // the field indexes vectors
                iterator = fieldInfo.GetVectorEncoding() switch
                {
                    VectorEncoding.BYTE => context.Reader().GetByteVectorValues(this.pclass.field).GetEnumerator(),
                    VectorEncoding.FLOAT16 => context.Reader().GetFloat16VectorValues(this.pclass.field).GetEnumerator(),
                    VectorEncoding.FLOAT32 => context.Reader().GetFloatVectorValues(this.pclass.field).GetEnumerator()};
            }
            else if (fieldInfo.GetDocValuesType() != DocValuesType.NONE)
            {
                // the field indexes doc values
                switch (fieldInfo.GetDocValuesType())
                {
                    case DocValuesType.NUMERIC:
                        iterator = context.Reader().GetNumericDocValues(this.pclass.field);
                        break;
                    case DocValuesType.BINARY:
                        iterator = context.Reader().GetBinaryDocValues(this.pclass.field);
                        break;
                    case DocValuesType.SORTED:
                        iterator = context.Reader().GetSortedDocValues(this.pclass.field);
                        break;
                    case DocValuesType.SORTED_NUMERIC:
                        iterator = context.Reader().GetSortedNumericDocValues(this.pclass.field);
                        break;
                    case DocValuesType.SORTED_SET:
                        iterator = context.Reader().GetSortedSetDocValues(this.pclass.field);
                        break;
                    case DocValuesType.NONE:
                    default:
                        throw new InvalidOperationException();
                        break;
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

            return ConstantScoreScorerSupplier.FromIterator(iterator, Score(), scoreMode, context.Reader().MaxDoc());
        }

        public override int Count(LeafReaderContext context)
        {
            LeafReader reader = context.Reader();
            FieldInfos fieldInfos = reader.GetFieldInfos();
            FieldInfo fieldInfo = fieldInfos.FieldInfo(this.pclass.field);
            if (fieldInfo == null)
            {
                return 0;
            }

            if (fieldInfo.HasNorms())
            {
                // the field indexes norms
                // If every field has a value then we can shortcut
                if (reader.GetDocCount(this.pclass.field) == reader.MaxDoc())
                {
                    return reader.NumDocs();
                }

                return base.Count(context);
            }
            else if (fieldInfo.HasVectorValues())
            {
                // the field indexes vectors
                if (reader.HasDeletions() == false)
                {
                    return this.pclass.GetVectorValuesSize(fieldInfo, reader);
                }

                return base.Count(context);
            }
            else if (fieldInfo.GetDocValuesType() != DocValuesType.NONE)
            {
                // the field indexes doc values
                if (reader.HasDeletions() == false)
                {
                    if (fieldInfo.GetPointDimensionCount() > 0)
                    {
                        PointValues pointValues = reader.GetPointValues(this.pclass.field);
                        return pointValues == null ? 0 : pointValues.GetDocCount();
                    }
                    else if (fieldInfo.GetIndexOptions() != IndexOptions.NONE)
                    {
                        Terms terms = reader.Terms(this.pclass.field);
                        return terms == null ? 0 : terms.GetDocCount();
                    }
                    else if (fieldInfo.DocValuesSkipIndexType() != DocValuesSkipIndexType.NONE)
                    {
                        DocValuesSkipper docValuesSkipper = reader.GetDocValuesSkipper(this.pclass.field);
                        return docValuesSkipper == null ? 0 : docValuesSkipper.DocCount();
                    }
                }

                return base.Count(context);
            }
            else
            {
                throw new InvalidOperationException(this.pclass.BuildErrorMsg(fieldInfo));
            }
        }

        public override bool IsCacheable(LeafReaderContext context)
        {
            FieldInfos fieldInfos = context.Reader().GetFieldInfos();
            FieldInfo fieldInfo = fieldInfos.FieldInfo(this.pclass.field);
            if (fieldInfo != null && fieldInfo.GetDocValuesType() != DocValuesType.NONE)
            {
                return DocValues.IsCacheable(context, this.pclass.field);
            }

            return true;
        }

        private readonly Lucene.Search.Query query;
        private readonly float boost;
        private readonly FieldExistsQuery pclass;
        private readonly ScoreMode scoreMode;
        public AnonymousConstantScoreWeight(Lucene.Search.Query query, float boost, FieldExistsQuery pclass, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.pclass = pclass;
            this.scoreMode = scoreMode;
        }
    }

    private string BuildErrorMsg(FieldInfo fieldInfo)
    {
        return "FieldExistsQuery requires that the field indexes doc values, norms or vectors, but field '" + fieldInfo.name + "' exists and indexes neither of these data structures";
    }

    private int GetVectorValuesSize(FieldInfo fi, LeafReader reader)
    {
        if (Asserts.Enabled && !(fi.name.Equals(field)))
            throw new InvalidOperationException("fi.name.Equals(field)");
        return fi.GetVectorEncoding() switch
        {
            VectorEncoding.BYTE => ((Func<int>)(() =>
            {
                ByteVectorValues byteVectorValues = reader.GetByteVectorValues(field);
                if (Asserts.Enabled && !(byteVectorValues != null))
                    throw new InvalidOperationException("unexpected null byte vector values");
                return byteVectorValues.Size();
            }))(),
            VectorEncoding.FLOAT16 => ((Func<int>)(() =>
            {
                Float16VectorValues float16VectorValues = reader.GetFloat16VectorValues(field);
                if (Asserts.Enabled && !(float16VectorValues != null))
                    throw new InvalidOperationException("unexpected null float vector values");
                return float16VectorValues.Size();
            }))(),
            VectorEncoding.FLOAT32 => ((Func<int>)(() =>
            {
                FloatVectorValues floatVectorValues = reader.GetFloatVectorValues(field);
                if (Asserts.Enabled && !(floatVectorValues != null))
                    throw new InvalidOperationException("unexpected null float vector values");
                return floatVectorValues.Size();
            }))()};
    }
}