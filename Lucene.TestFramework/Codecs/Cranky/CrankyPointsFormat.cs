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

    public override PointsWriter FieldsWriter(SegmentWriteState state)
    {
        return new CrankyPointsWriter(@delegate.FieldsWriter(state), random);
    }

    public override PointsReader FieldsReader(SegmentReadState state)
    {
        return new CrankyPointsReader(this, @delegate.FieldsReader(state), random);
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
                throw new System.IO.IOException("Fake IOException");
            }

            @delegate.WriteField(fieldInfo, values);
        }

        public override void Finish()
        {
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException");
            }

            @delegate.Finish();
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException");
            }
        }

        public override void Merge(MergeState mergeState)
        {
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException");
            }

            @delegate.Merge(mergeState);
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException");
            }
        }

        public override void Dispose()
        {
            @delegate.Dispose();
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException");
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
                throw new System.IO.IOException("Fake IOException");
            }

            @delegate.CheckIntegrity(merge);
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException");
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

        private sealed class AnonymousLuceneIndexPointValuesPointTree : Lucene.Index.PointValues.PointTree
        {
            public Lucene.Index.PointValues.PointTree Clone()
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

            public byte[] GetMinPackedValue()
            {
                return pointTree.GetMinPackedValue();
            }

            public byte[] GetMaxPackedValue()
            {
                return pointTree.GetMaxPackedValue();
            }

            public long Size()
            {
                return pointTree.Size();
            }

            public void VisitDocIDs(Lucene.Index.PointValues.IntersectVisitor visitor)
            {
                if (this.pclass.random.NextInt(100) == 0)
                {
                    throw new System.IO.IOException("Fake IOException");
                }

                pointTree.VisitDocIDs(visitor);
                if (this.pclass.random.NextInt(100) == 0)
                {
                    throw new System.IO.IOException("Fake IOException");
                }
            }

            public void VisitDocValues(Lucene.Index.PointValues.IntersectVisitor visitor)
            {
                if (this.pclass.random.NextInt(100) == 0)
                {
                    throw new System.IO.IOException("Fake IOException");
                }

                pointTree.VisitDocValues(visitor);
                if (this.pclass.random.NextInt(100) == 0)
                {
                    throw new System.IO.IOException("Fake IOException");
                }
            }

            object System.ICloneable.Clone()
            {
                return Clone();
            }

            private readonly CrankyPointsFormat pclass;
            private readonly Lucene.Index.PointValues.PointTree pointTree;
            public AnonymousLuceneIndexPointValuesPointTree(CrankyPointsFormat pclass, Lucene.Index.PointValues.PointTree pointTree)
            {
                this.pclass = pclass;
                this.pointTree = pointTree;
            }
        }

        private sealed class AnonymousPointValues : PointValues
        {
            public override Lucene.Index.PointValues.PointTree GetPointTree()
            {
                Lucene.Index.PointValues.PointTree pointTree = @delegate.GetPointTree();
                return new AnonymousLuceneIndexPointValuesPointTree(this.pclass.pclass, pointTree);
            }

            public override byte[] GetMinPackedValue()
            {
                if (this.pclass.random.NextInt(100) == 0)
                {
                    throw new System.IO.IOException("Fake IOException");
                }

                return @delegate.GetMinPackedValue();
            }

            public override byte[] GetMaxPackedValue()
            {
                if (this.pclass.random.NextInt(100) == 0)
                {
                    throw new System.IO.IOException("Fake IOException");
                }

                return @delegate.GetMaxPackedValue();
            }

            public override int GetNumDimensions()
            {
                if (this.pclass.random.NextInt(100) == 0)
                {
                    throw new System.IO.IOException("Fake IOException");
                }

                return @delegate.GetNumDimensions();
            }

            public override int GetNumIndexDimensions()
            {
                if (this.pclass.random.NextInt(100) == 0)
                {
                    throw new System.IO.IOException("Fake IOException");
                }

                return @delegate.GetNumIndexDimensions();
            }

            public override int GetBytesPerDimension()
            {
                if (this.pclass.random.NextInt(100) == 0)
                {
                    throw new System.IO.IOException("Fake IOException");
                }

                return @delegate.GetBytesPerDimension();
            }

            public override long Size()
            {
                return @delegate.Size();
            }

            public override int GetDocCount()
            {
                return @delegate.GetDocCount();
            }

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
                throw new System.IO.IOException("Fake IOException");
            }
        }
        private readonly CrankyPointsFormat pclass;
    }
}
