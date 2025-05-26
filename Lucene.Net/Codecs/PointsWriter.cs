using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Codecs;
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
                        maxPointCount += values.Count();
                    }
                }
            }
        }

        long finalMaxPointCount = maxPointCount;
        WriteField(fieldInfo, new AnonymousPointsReader());
    }

    private sealed class AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor : Org.Apache.Lucene.Index.PointValues.IntersectVisitor
    {
        public void Visit(int docID)
        {
            // Should never be called during #visitDocValues()
            throw new InvalidOperationException();
        }

        public void Visit(int docID, byte[] packedValue)
        {
            int newDocID = docMap[docID];
            if (newDocID != -1)
            {
                // Not deleted:
                mergedVisitor.Visit(newDocID, packedValue);
            }
        }

        public Org.Apache.Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            // Forces this segment's PointsReader to always visit all docs +
            // values:
            return Relation.CELL_CROSSES_QUERY;
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexPointValuesPointTree : Org.Apache.Lucene.Index.PointValues.PointTree
    {
        public Org.Apache.Lucene.Index.PointValues.PointTree Clone()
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

        public void VisitDocIDs(Org.Apache.Lucene.Index.PointValues.IntersectVisitor visitor)
        {
            throw new NotSupportedException();
        }

        public void VisitDocValues(Org.Apache.Lucene.Index.PointValues.IntersectVisitor mergedVisitor)
        {
            for (int i = 0; i < mergeState.pointsReaders.length; i++)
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
                values.GetPointTree().VisitDocValues(new AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor());
            }
        }

        object System.ICloneable.Clone()
        {
            return Clone();
        }
    }

    private sealed class AnonymousPointValues : PointValues
    {
        public override Org.Apache.Lucene.Index.PointValues.PointTree GetPointTree()
        {
            return new AnonymousOrgApacheLuceneIndexPointValuesPointTree();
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
        public override void Dispose()
        {
        }

        public override PointValues GetValues(string fieldName)
        {
            if (fieldName.Equals(fieldInfo.name) == false)
            {
                throw new ArgumentException("field name must match the field being merged");
            }

            return new AnonymousPointValues();
        }

        public override void CheckIntegrity()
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
                reader.CheckIntegrity();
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
