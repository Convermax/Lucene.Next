using Lucene.Search;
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

namespace Lucene.Index;
internal abstract class DocValuesLeafReader : LeafReader
{
    public override CacheHelper GetCoreCacheHelper()
    {
        throw new NotSupportedException();
    }

    public override Terms Terms(string field)
    {
        throw new NotSupportedException();
    }

    public override NumericDocValues GetNormValues(string field)
    {
        throw new NotSupportedException();
    }

    public override Bits GetLiveDocs()
    {
        throw new NotSupportedException();
    }

    public override PointValues GetPointValues(string field)
    {
        throw new NotSupportedException();
    }

    public override FloatVectorValues GetFloatVectorValues(string field)
    {
        throw new NotSupportedException();
    }

    public override ByteVectorValues GetByteVectorValues(string field)
    {
        throw new NotSupportedException();
    }

    public sealed override Float16VectorValues GetFloat16VectorValues(string field)
    {
        throw new NotSupportedException();
    }

    public override void SearchNearestVectors(string field, float[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        throw new NotSupportedException();
    }

    public override void SearchNearestVectors(string field, byte[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        throw new NotSupportedException();
    }

    public override void SearchNearestVectors(string field, short[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        throw new NotSupportedException();
    }

    public override void CheckIntegrity()
    {
        throw new NotSupportedException();
    }

    public override LeafMetaData GetMetaData()
    {
        throw new NotSupportedException();
    }

    public override TermVectors TermVectors()
    {
        throw new NotSupportedException();
    }

    public override int NumDocs()
    {
        throw new NotSupportedException();
    }

    public override int MaxDoc()
    {
        throw new NotSupportedException();
    }

    public override StoredFields StoredFields()
    {
        throw new NotSupportedException();
    }

    public override void DoClose()
    {
        throw new NotSupportedException();
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        throw new NotSupportedException();
    }

    public override DocValuesSkipper GetDocValuesSkipper(string field)
    {
        throw new NotSupportedException();
    }
}