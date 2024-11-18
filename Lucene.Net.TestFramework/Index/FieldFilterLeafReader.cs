using Lucene.Index;
using Lucene.Util;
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

namespace Lucene.Tests.Index;
public sealed class FieldFilterLeafReader : FilterLeafReader
{
    private readonly HashSet<string> fields;
    private readonly bool negate;
    private readonly FieldInfos fieldInfos;
    public FieldFilterLeafReader(LeafReader @in, HashSet<string> fields, bool negate) : base(@in)
    {
        this.fields = fields;
        this.negate = negate;
        List<FieldInfo> filteredInfos = new List<FieldInfo>();
        foreach (FieldInfo fi in @in.GetFieldInfos())
        {
            if (HasField(fi.name))
            {
                filteredInfos.Add(fi);
            }
        }

        fieldInfos = new FieldInfos(filteredInfos.ToArray<FieldInfo[]>());
    }

    internal bool HasField(string field)
    {
        return negate ^ fields.Contains(field);
    }

    public override FieldInfos GetFieldInfos()
    {
        return fieldInfos;
    }

    public override TermVectors TermVectors()
    {
        TermVectors orig = base.TermVectors();
        return new AnonymousTermVectors(orig);
    }

    private sealed class AnonymousTermVectors : TermVectors
    {
        public override Fields Get(int docID)
        {
            Fields f = orig[docID];
            if (f == null)
            {
                return null;
            }

            f = new FieldFilterFields(f);
            // we need to check for emptiness, so we can return
            // null:
            return f.GetEnumerator().HasNext() ? f : null;
        }

        private readonly TermVectors orig;
        public AnonymousTermVectors(TermVectors orig)
        {
            this.orig = orig;
        }
    }

    public override StoredFields StoredFields()
    {
        StoredFields orig = base.StoredFields();
        return new AnonymousStoredFields(orig, this);
    }

    private sealed class AnonymousStoredFieldVisitor : StoredFieldVisitor
    {
        private StoredFieldVisitor visitor;
        private readonly FieldFilterLeafReader pclass;

        public AnonymousStoredFieldVisitor(StoredFieldVisitor visitor, FieldFilterLeafReader pclass)
        {
            this.visitor = visitor;
            this.pclass = pclass;
        }

        public override void BinaryField(FieldInfo fieldInfo, byte[] value)
        {
            visitor.BinaryField(fieldInfo, value);
        }

        public override void StringField(FieldInfo fieldInfo, string value)
        {
            visitor.StringField(fieldInfo, Objects.RequireNonNull(value, "String value should not be null"));
        }

        public override void IntField(FieldInfo fieldInfo, int value)
        {
            visitor.IntField(fieldInfo, value);
        }

        public override void LongField(FieldInfo fieldInfo, long value)
        {
            visitor.LongField(fieldInfo, value);
        }

        public override void FloatField(FieldInfo fieldInfo, float value)
        {
            visitor.FloatField(fieldInfo, value);
        }

        public override void DoubleField(FieldInfo fieldInfo, double value)
        {
            visitor.DoubleField(fieldInfo, value);
        }

        public override Status NeedsField(FieldInfo fieldInfo)
        {
            return this.pclass.HasField(fieldInfo.name) ? visitor.NeedsField(fieldInfo) : Status.NO;
        }
    }

    private sealed class AnonymousStoredFields : StoredFields
    {
        public override void Document(int docID, StoredFieldVisitor visitor)
        {
            orig.Document(docID, new AnonymousStoredFieldVisitor(visitor, pclass));
        }

        private readonly StoredFields orig;
        private readonly FieldFilterLeafReader pclass;

        public AnonymousStoredFields(StoredFields orig, FieldFilterLeafReader pclass)
        {
            this.orig = orig;
            this.pclass = pclass;
        }
    }

    public override Terms Terms(string field)
    {
        return HasField(field) ? base.Terms(field) : null;
    }

    public override BinaryDocValues GetBinaryDocValues(string field)
    {
        return HasField(field) ? base.GetBinaryDocValues(field) : null;
    }

    public override SortedDocValues GetSortedDocValues(string field)
    {
        return HasField(field) ? base.GetSortedDocValues(field) : null;
    }

    public override SortedNumericDocValues GetSortedNumericDocValues(string field)
    {
        return HasField(field) ? base.GetSortedNumericDocValues(field) : null;
    }

    public override SortedSetDocValues GetSortedSetDocValues(string field)
    {
        return HasField(field) ? base.GetSortedSetDocValues(field) : null;
    }

    public override NumericDocValues GetNormValues(string field)
    {
        return HasField(field) ? base.GetNormValues(field) : null;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder("FieldFilterLeafReader(reader=");
        sb.Append(@in).Append(", fields=");
        if (negate)
            sb.Append('!');
        return sb.Append(fields).Append(')').ToString();
    }

    private class FieldFilterFields : Lucene.Index.FilterLeafReader.FilterFields
    {
        public FieldFilterFields(Fields @in) : base(@in)
        {
        }

        public override int Size()
        {
            // this information is not cheap, return -1 like MultiFields does:
            return -1;
        }

        public override IEnumerator<string> GetEnumerator()
        {
            return new AnonymousFilterIterator(base.GetEnumerator(), this);
        }

        private sealed class AnonymousFilterIterator : FilterIterator<string, string>
        {
            protected override bool PredicateFunction(string field)
            {
                return this.pclass.pclass.HasField(field);
            }

            public override bool MoveNext()
            {
                throw new NotImplementedException();
            }

            public override void Reset()
            {
                throw new NotImplementedException();
            }

            public override void Dispose()
            {
                throw new NotImplementedException();
            }

            private readonly System.Collections.Generic.IEnumerator<string> baseIterator;
            private readonly FieldFilterFields pclass;
            public AnonymousFilterIterator(System.Collections.Generic.IEnumerator<string> baseIterator, FieldFilterFields pclass) : base(baseIterator)
            {
                this.pclass = pclass;
            }
        }

        public override Terms Terms(string field)
        {
            return this.pclass.HasField(field) ? base.Terms(field) : null;
        }

        private readonly FieldFilterLeafReader pclass;
    }

    public override CacheHelper GetCoreCacheHelper()
    {
        return null;
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return null;
    }
}