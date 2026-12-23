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

namespace Lucene.Codecs;
public abstract class PointsWriter : IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected PointsWriter()
    {
    }

    /// <summary>
    /// Write all values contained in the provided reader
    /// </summary>
    public abstract void WriteField(FieldInfo fieldInfo, PointsReader values);
    /// <summary>
    /// Default naive merge implementation for one field: it just re-indexes all the values from the
    /// incoming segment. The default codec overrides this for 1D fields and uses a faster but more
    /// complex implementation.
    /// </summary>
    protected virtual void MergeOneField(MergeState mergeState, FieldInfo fieldInfo)
    {
        long maxPointCount = 0;
        for (int i = 0; i < mergeState.pointsReaders.Length; i++)
        {
            PointsReader pointsReader = mergeState.pointsReaders[i];
            if (pointsReader != null)
            {
                FieldInfo readerFieldInfo = mergeState.fieldInfos[i].FieldInfo(fieldInfo.name);
                if (readerFieldInfo != null && readerFieldInfo.GetPointDimensionCount() > 0)
                {
                    PointValues values = pointsReader.GetValues(fieldInfo.name);
                    if (values != null)
                    {
                        maxPointCount += values.Size();
                    }
                }
            }
        }

        long finalMaxPointCount = maxPointCount;
        WriteField(fieldInfo, new AnonymousPointsReader(mergeState, fieldInfo, finalMaxPointCount));
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor : Lucene.Index.PointValues.IntersectVisitor
    {
        private MergeState.DocMap docMap;
        private PointValues.IntersectVisitor mergedVisitor;

        public AnonymousLuceneIndexPointValuesIntersectVisitor(MergeState.DocMap docMap, PointValues.IntersectVisitor mergedVisitor)
        {
            this.docMap = docMap;
            this.mergedVisitor = mergedVisitor;
        }

        public override void Visit(int docID)
        {
            // Should never be called during #visitDocValues()
            throw new InvalidOperationException();
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            int newDocID = docMap(docID);
            if (newDocID != -1)
            {
                // Not deleted:
                mergedVisitor.Visit(newDocID, packedValue);
            }
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            // Forces this segment's PointsReader to always visit all docs +
            // values:
            return PointValues.Relation.CELL_CROSSES_QUERY;
        }

        public override void Grow(int count)
        {
            mergedVisitor.Grow(count);
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesPointTree : Lucene.Index.PointValues.PointTree
    {
        private MergeState mergeState;
        private string fieldName;
        private long finalMaxPointCount;

        public AnonymousLuceneIndexPointValuesPointTree(MergeState mergeState, string fieldName, long finalMaxPointCount)
        {
            this.mergeState = mergeState;
            this.fieldName = fieldName;
            this.finalMaxPointCount = finalMaxPointCount;
        }

        public Lucene.Index.PointValues.PointTree Clone()
        {
            throw new NotSupportedException();
        }

        public bool MoveToChild()
        {
            return false;
        }

        public bool MoveToSibling()
        {
            return false;
        }

        public bool MoveToParent()
        {
            return false;
        }

        public byte[] GetMinPackedValue()
        {
            throw new NotSupportedException();
        }

        public byte[] GetMaxPackedValue()
        {
            throw new NotSupportedException();
        }

        public long Size()
        {
            return finalMaxPointCount;
        }

        public void VisitDocIDs(Lucene.Index.PointValues.IntersectVisitor visitor)
        {
            throw new NotSupportedException();
        }

        public void VisitDocValues(Lucene.Index.PointValues.IntersectVisitor mergedVisitor)
        {
            for (int i = 0; i < mergeState.pointsReaders.Length; i++)
            {
                PointsReader pointsReader = mergeState.pointsReaders[i];
                if (pointsReader == null)
                {
                    // This segment has no points
                    continue;
                }

                FieldInfo readerFieldInfo = mergeState.fieldInfos[i].FieldInfo(fieldName);
                if (readerFieldInfo == null)
                {
                    // This segment never saw this field
                    continue;
                }

                if (readerFieldInfo.GetPointDimensionCount() == 0)
                {
                    // This segment saw this field, but the field did not index points in it:
                    continue;
                }

                PointValues values = pointsReader.GetValues(fieldName);
                if (values == null)
                {
                    continue;
                }

                MergeState.DocMap docMap = mergeState.docMaps[i];
                values.GetPointTree().VisitDocValues(new AnonymousLuceneIndexPointValuesIntersectVisitor(docMap,mergedVisitor));
            }
        }

        object System.ICloneable.Clone()
        {
            return Clone();
        }
    }

    private sealed class AnonymousPointValues : PointValues
    {
        private MergeState mergeState;
        private string fieldName;
        private long finalMaxPointCount;

        public AnonymousPointValues(MergeState mergeState, string fieldName, long finalMaxPointCount)
        {
            this.mergeState = mergeState;
            this.fieldName = fieldName;
            this.finalMaxPointCount = finalMaxPointCount;
        }

        public override Lucene.Index.PointValues.PointTree GetPointTree()
        {
            return new AnonymousLuceneIndexPointValuesPointTree(mergeState, fieldName, finalMaxPointCount);
        }

        public override byte[] GetMinPackedValue()
        {
            throw new NotSupportedException();
        }

        public override byte[] GetMaxPackedValue()
        {
            throw new NotSupportedException();
        }

        public override int GetNumDimensions()
        {
            throw new NotSupportedException();
        }

        public override int GetNumIndexDimensions()
        {
            throw new NotSupportedException();
        }

        public override int GetBytesPerDimension()
        {
            throw new NotSupportedException();
        }

        public override long Size()
        {
            return finalMaxPointCount;
        }

        public override int GetDocCount()
        {
            throw new NotSupportedException();
        }
    }

    private sealed class AnonymousPointsReader : PointsReader
    {
        private MergeState mergeState;
        private long finalMaxPointCount;
        private FieldInfo fieldInfo;

        public AnonymousPointsReader(MergeState mergeState, FieldInfo fieldInfo, long finalMaxPointCount)
        {
            this.mergeState = mergeState;
            this.finalMaxPointCount = finalMaxPointCount;
            this.fieldInfo = fieldInfo;
        }

        public override void Dispose()
        {
        }

        public override PointValues GetValues(string fieldName)
        {
            if (fieldName.Equals(fieldInfo.name) == false)
            {
                throw new ArgumentException("field name must match the field being merged");
            }

            return new AnonymousPointValues(mergeState, fieldName, finalMaxPointCount);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>
    /// Default merge implementation to merge incoming points readers by visiting all their points and
    /// adding to this writer
    /// </summary>
    public virtual void Merge(MergeState mergeState)
    {
        // check each incoming reader
        foreach (PointsReader reader in mergeState.pointsReaders)
        {
            if (reader != null)
            {
                mergeState.CheckAborted();
                reader.CheckIntegrity(mergeState.oneMerge);
            }
        }

        // merge field at a time
        foreach (FieldInfo fieldInfo in mergeState.mergeFieldInfos)
        {
            if (fieldInfo.GetPointDimensionCount() != 0)
            {
                MergeOneField(mergeState, fieldInfo);
            }
        }

        Finish();
    }

    /// <summary>
    /// Called once at the end before close
    /// </summary>
    public abstract void Finish();
    public abstract void Dispose();
}
