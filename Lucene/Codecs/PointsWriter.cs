using Lucene.Index;

namespace Lucene.Codecs;

/// <summary>
/// Abstract API to write points
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
        for (int i = 0; i < mergeState.PointsReaders.Length; i++)
        {
            PointsReader pointsReader = mergeState.PointsReaders[i];
            if (pointsReader != null)
            {
                FieldInfo readerFieldInfo = mergeState.FieldInfos[i].GetFieldInfo(fieldInfo.Name);
                if (readerFieldInfo != null && readerFieldInfo.PointDimensionCount > 0)
                {
                    PointValues values = pointsReader.GetValues(fieldInfo.Name);
                    if (values != null)
                    {
                        maxPointCount += values.Count;
                    }
                }
            }
        }

        long finalMaxPointCount = maxPointCount;
        WriteField(fieldInfo, new AnonymousPointsReader(mergeState, fieldInfo, finalMaxPointCount));
    }

    private sealed class AnonymousIntersectVisitor : PointValues.IntersectVisitor
    {
        private MergeState.DocMap docMap;
        private PointValues.IntersectVisitor mergedVisitor;

        public AnonymousIntersectVisitor(MergeState.DocMap docMap, PointValues.IntersectVisitor mergedVisitor)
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

        public override PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            // Forces this segment's PointsReader to always visit all docs +
            // values:
            return PointValues.Relation.CellCrossesQuery;
        }

        public override void Grow(int count)
        {
            mergedVisitor.Grow(count);
        }
    }

    private sealed class AnonymousPointTree : PointValues.IPointTree
    {
        private MergeState mergeState;
        private string fieldName;
        private long finalMaxPointCount;

        public AnonymousPointTree(MergeState mergeState, string fieldName, long finalMaxPointCount)
        {
            this.mergeState = mergeState;
            this.fieldName = fieldName;
            this.finalMaxPointCount = finalMaxPointCount;
        }

        public PointValues.IPointTree Clone()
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

        public byte[] MinPackedValue
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public byte[] MaxPackedValue
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public long Count => finalMaxPointCount;

        public void VisitDocIDs(PointValues.IntersectVisitor visitor)
        {
            throw new NotSupportedException();
        }

        public void VisitDocValues(PointValues.IntersectVisitor mergedVisitor)
        {
            for (int i = 0; i < mergeState.PointsReaders.Length; i++)
            {
                PointsReader pointsReader = mergeState.PointsReaders[i];
                if (pointsReader == null)
                {
                    // This segment has no points
                    continue;
                }

                FieldInfo readerFieldInfo = mergeState.FieldInfos[i].GetFieldInfo(fieldName);
                if (readerFieldInfo == null)
                {
                    // This segment never saw this field
                    continue;
                }

                if (readerFieldInfo.PointDimensionCount == 0)
                {
                    // This segment saw this field, but the field did not index points in it:
                    continue;
                }

                PointValues values = pointsReader.GetValues(fieldName);
                if (values == null)
                {
                    continue;
                }

                MergeState.DocMap docMap = mergeState.DocMaps[i];
                values.GetPointTree().VisitDocValues(new AnonymousIntersectVisitor(docMap, mergedVisitor));
            }
        }

        object ICloneable.Clone()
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

        public override PointValues.IPointTree GetPointTree()
        {
            return new AnonymousPointTree(mergeState, fieldName, finalMaxPointCount);
        }

        public override byte[] MinPackedValue
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override byte[] MaxPackedValue
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override int NumDimensions
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override int NumIndexDimensions
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override int BytesPerDimension
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override long Count => finalMaxPointCount;

        public override int DocCount
        {
            get
            {
                throw new NotSupportedException();
            }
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
            if (fieldName.Equals(fieldInfo.Name) == false)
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
        foreach (PointsReader reader in mergeState.PointsReaders)
        {
            if (reader != null)
            {
                mergeState.CheckAborted();
                reader.CheckIntegrity(mergeState.OneMerge);
            }
        }

        // merge field at a time
        foreach (FieldInfo fieldInfo in mergeState.MergeFieldInfos)
        {
            if (fieldInfo.PointDimensionCount != 0)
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
