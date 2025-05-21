using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Index;
public abstract class FilterCodecReader : CodecReader
{
    /// <summary>
    /// Get the wrapped instance by <code>reader</code> as long as this reader is an instance of {@link
    /// FilterCodecReader}.
    /// </summary>
    public static CodecReader Unwrap(CodecReader reader)
    {
        while (reader is FilterCodecReader)
        {
            reader = ((FilterCodecReader)(reader)).GetDelegate();
        }

        return reader;
    }

    /// <summary>
    /// The underlying CodecReader instance.
    /// </summary>
    protected readonly CodecReader @in;
    /// <summary>
    /// Creates a new FilterCodecReader.
    /// </summary>
    /// <param name = "in">the underlying CodecReader instance.</param>
    public FilterCodecReader(CodecReader @in)
    {
        this.@in = Objects.RequireNonNull(@in);
    }

    public override StoredFieldsReader GetFieldsReader()
    {
        return @in.GetFieldsReader();
    }

    public override TermVectorsReader GetTermVectorsReader()
    {
        return @in.GetTermVectorsReader();
    }

    public override NormsProducer GetNormsReader()
    {
        return @in.GetNormsReader();
    }

    public override DocValuesProducer GetDocValuesReader()
    {
        return @in.GetDocValuesReader();
    }

    public override FieldsProducer GetPostingsReader()
    {
        return @in.GetPostingsReader();
    }

    public override Bits GetLiveDocs()
    {
        return @in.GetLiveDocs();
    }

    public override FieldInfos GetFieldInfos()
    {
        return @in.GetFieldInfos();
    }

    public override PointsReader GetPointsReader()
    {
        return @in.GetPointsReader();
    }

    public override KnnVectorsReader GetVectorReader()
    {
        return @in.GetVectorReader();
    }

    public override int NumDocs()
    {
        return @in.NumDocs();
    }

    public override int MaxDoc()
    {
        return @in.MaxDoc();
    }

    public override LeafMetaData GetMetaData()
    {
        return @in.GetMetaData();
    }

    protected override void DoClose()
    {
        @in.DoClose();
    }

    public override void CheckIntegrity()
    {
        @in.CheckIntegrity();
    }

    /// <summary>
    /// Returns the wrapped {@link CodecReader}.
    /// </summary>
    public virtual CodecReader GetDelegate()
    {
        return @in;
    }

    /// <summary>
    /// Returns a filtered codec reader with the given live docs and numDocs.
    /// </summary>
    internal static FilterCodecReader WrapLiveDocs(CodecReader reader, Bits liveDocs, int numDocs)
    {
        return new AnonymousFilterCodecReader(reader, reader, liveDocs, numDocs);
    }

    private sealed class AnonymousFilterCodecReader : FilterCodecReader
    {
        public override CacheHelper GetCoreCacheHelper()
        {
            return reader.GetCoreCacheHelper();
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            // we are altering live docs
            return null;
        }

        public override Bits GetLiveDocs()
        {
            return liveDocs;
        }

        public override int NumDocs()
        {
            return numDocs;
        }

        private readonly Org.Apache.Lucene.Index.CodecReader reader;
        private readonly CodecReader reader;
        private readonly Bits liveDocs;
        private readonly int numDocs;
        public AnonymousFilterCodecReader(Org.Apache.Lucene.Index.CodecReader reader, CodecReader reader, Bits liveDocs, int numDocs) : base(reader)
        {
            this.reader = reader;
            this.reader = reader;
            this.liveDocs = liveDocs;
            this.numDocs = numDocs;
        }
    }
}