using Lucene.Codecs;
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
public class MergingCodecReader : FilterCodecReader
{
    private readonly CloseableThreadLocal<StoredFieldsReader> fieldsReader = new AnonymousCloseableThreadLocal(this);
    private sealed class AnonymousCloseableThreadLocal : CloseableThreadLocal
    {
        protected StoredFieldsReader InitialValue()
        {
            return this.pclass.@in.GetFieldsReader().GetMergeInstance();
        }

        private readonly MergingCodecReader pclass;
        public AnonymousCloseableThreadLocal(MergingCodecReader pclass)
        {
            this.pclass = pclass;
        }
    }

    private readonly CloseableThreadLocal<NormsProducer> normsReader = new AnonymousCloseableThreadLocal1(this);
    private sealed class AnonymousCloseableThreadLocal1 : CloseableThreadLocal
    {
        protected NormsProducer InitialValue()
        {
            NormsProducer norms = this.pclass.@in.GetNormsReader();
            if (norms == null)
            {
                return null;
            }
            else
            {
                return norms.GetMergeInstance();
            }
        }

        private readonly MergingCodecReader pclass;
        public AnonymousCloseableThreadLocal1(MergingCodecReader pclass)
        {
            this.pclass = pclass;
        }
    }

    private readonly CloseableThreadLocal<DocValuesProducer> docValuesReader = new AnonymousCloseableThreadLocal2(this);
    private sealed class AnonymousCloseableThreadLocal2 : CloseableThreadLocal
    {
        protected DocValuesProducer InitialValue()
        {
            DocValuesProducer docValues = this.pclass.@in.GetDocValuesReader();
            if (docValues == null)
            {
                return null;
            }
            else
            {
                return docValues.GetMergeInstance();
            }
        }

        private readonly MergingCodecReader pclass;
        public AnonymousCloseableThreadLocal2(MergingCodecReader pclass)
        {
            this.pclass = pclass;
        }
    }

    // TODO: other formats too
    /// <summary>
    /// Wrap the given instance.
    /// </summary>
    public MergingCodecReader(CodecReader @in) : base(@in)
    {
        fieldsReader = new AnonymousCloseableThreadLocal(this);
        normsReader = new AnonymousCloseableThreadLocal1(this);
        docValuesReader = new AnonymousCloseableThreadLocal2(this);
    }

    public override StoredFieldsReader GetFieldsReader()
    {
        return fieldsReader.Get();
    }

    public override NormsProducer GetNormsReader()
    {
        return normsReader.Get();
    }

    public override DocValuesProducer GetDocValuesReader()
    {
        return docValuesReader.Get();
    }

    public override CacheHelper GetCoreCacheHelper()
    {
        // same content, we can delegate
        return @in.GetCoreCacheHelper();
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        // same content, we can delegate
        return @in.GetReaderCacheHelper();
    }
}