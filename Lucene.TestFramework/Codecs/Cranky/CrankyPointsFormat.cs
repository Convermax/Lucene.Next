using Lucene.Codecs;
using Lucene.Index;

namespace Lucene.Tests.Codecs.Cranky;

internal class CrankyPointsFormat : PointsFormat
{
    internal PointsFormat @delegate;
    internal Random random;
    internal CrankyPointsFormat(PointsFormat @delegate, Random random)
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override PointsWriter GetFieldsWriter(SegmentWriteState state)
    {
        return new CrankyPointsWriter(@delegate.GetFieldsWriter(state), random);
    }

    public override PointsReader GetFieldsReader(SegmentReadState state)
    {
        return new CrankyPointsReader(this, @delegate.GetFieldsReader(state), random);
    }

    internal class CrankyPointsWriter : PointsWriter
    {
        internal readonly PointsWriter @delegate;
        internal readonly Random random;
        public CrankyPointsWriter(PointsWriter @delegate, Random random)
        {
            this.@delegate = @delegate;
            this.random = random;
        }

        public override void WriteField(FieldInfo fieldInfo, PointsReader values)
        {
            if (random.NextInt(100) == 0)
            {
                throw new IOException("Fake IOException");
            }

            @delegate.WriteField(fieldInfo, values);
        }

        public override void Finish()
        {
            if (random.NextInt(100) == 0)
            {
                throw new IOException("Fake IOException");
            }

            @delegate.Finish();
            if (random.NextInt(100) == 0)
            {
                throw new IOException("Fake IOException");
            }
        }

        public override void Merge(MergeState mergeState)
        {
            if (random.NextInt(100) == 0)
            {
                throw new IOException("Fake IOException");
            }

            @delegate.Merge(mergeState);
            if (random.NextInt(100) == 0)
            {
                throw new IOException("Fake IOException");
            }
        }

        public override void Dispose()
        {
            @delegate.Dispose();
            if (random.NextInt(100) == 0)
            {
                throw new IOException("Fake IOException");
            }
        }
    }

    internal class CrankyPointsReader : PointsReader
    {
        internal readonly PointsReader @delegate;
        internal readonly Random random;
        public CrankyPointsReader(CrankyPointsFormat pclass, PointsReader @delegate, Random random)
        {
            this.pclass = pclass;
            this.@delegate = @delegate;
            this.random = random;
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            if (random.NextInt(100) == 0)
            {
                throw new IOException("Fake IOException");
            }

            @delegate.CheckIntegrity(merge);
            if (random.NextInt(100) == 0)
            {
                throw new IOException("Fake IOException");
            }
        }

        public override PointValues GetValues(string fieldName)
        {
            PointValues @delegate = this.@delegate.GetValues(fieldName);
            if (@delegate == null)
            {
                return null;
            }

            return new AnonymousPointValues(this, @delegate);
        }

        private sealed class AnonymousPointTree : PointValues.IPointTree
        {
            public PointValues.IPointTree Clone()
            {
                return pointTree.Clone();
            }

            public bool MoveToChild()
            {
                return pointTree.MoveToChild();
            }

            public bool MoveToSibling()
            {
                return pointTree.MoveToSibling();
            }

            public bool MoveToParent()
            {
                return pointTree.MoveToParent();
            }

            public byte[] MinPackedValue => pointTree.MinPackedValue;

            public byte[] MaxPackedValue => pointTree.MaxPackedValue;

            public long Count => pointTree.Count;

            public void VisitDocIDs(PointValues.IntersectVisitor visitor)
            {
                if (this.pclass.random.NextInt(100) == 0)
                {
                    throw new IOException("Fake IOException");
                }

                pointTree.VisitDocIDs(visitor);
                if (this.pclass.random.NextInt(100) == 0)
                {
                    throw new IOException("Fake IOException");
                }
            }

            public void VisitDocValues(PointValues.IntersectVisitor visitor)
            {
                if (this.pclass.random.NextInt(100) == 0)
                {
                    throw new IOException("Fake IOException");
                }

                pointTree.VisitDocValues(visitor);
                if (this.pclass.random.NextInt(100) == 0)
                {
                    throw new IOException("Fake IOException");
                }
            }

            object ICloneable.Clone()
            {
                return Clone();
            }

            private readonly CrankyPointsFormat pclass;
            private readonly PointValues.IPointTree pointTree;
            public AnonymousPointTree(CrankyPointsFormat pclass, PointValues.IPointTree pointTree)
            {
                this.pclass = pclass;
                this.pointTree = pointTree;
            }
        }

        private sealed class AnonymousPointValues : PointValues
        {
            public override PointValues.IPointTree GetPointTree()
            {
                PointValues.IPointTree pointTree = @delegate.GetPointTree();
                return new AnonymousPointTree(this.pclass.pclass, pointTree);
            }

            public override byte[] MinPackedValue => @delegate.MinPackedValue;

            public override byte[] MaxPackedValue => @delegate.MaxPackedValue;

            public override int NumDimensions => @delegate.NumDimensions;

            public override int NumIndexDimensions => @delegate.NumIndexDimensions;

            public override int BytesPerDimension => @delegate.BytesPerDimension;

            public override long Count => @delegate.Count;

            public override int DocCount => @delegate.DocCount;

            private readonly CrankyPointsReader pclass;
            private readonly PointValues @delegate;

            public AnonymousPointValues(CrankyPointsReader pclass, PointValues @delegate)
            {
                this.pclass = pclass;
                this.@delegate = @delegate;
            }
        }

        public override void Dispose()
        {
            @delegate.Dispose();
            if (random.NextInt(100) == 0)
            {
                throw new IOException("Fake IOException");
            }
        }

        private readonly CrankyPointsFormat pclass;
    }
}
