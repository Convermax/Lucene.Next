using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Internal.Tests;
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

namespace Org.Apache.Lucene.Tests.Index;
public sealed class OwnCacheKeyMultiReader : MultiReader
{
    private static readonly IndexPackageAccess INDEX_PACKAGE_ACCESS = TestSecrets.GetIndexPackageAccess();
    private readonly HashSet<Org.Apache.Lucene.Index.IndexReader.ClosedListener> readerClosedListeners = new CopyOnWriteArraySet();
    private readonly CacheHelper cacheHelper = new AnonymousCacheHelper(this);
    private sealed class AnonymousCacheHelper : CacheHelper
    {
        private readonly Org.Apache.Lucene.Index.IndexReader.CacheKey cacheKey = INDEX_PACKAGE_ACCESS.NewCacheKey();
        public Org.Apache.Lucene.Index.IndexReader.CacheKey GetKey()
        {
            return cacheKey;
        }

        public void AddClosedListener(Org.Apache.Lucene.Index.IndexReader.ClosedListener listener)
        {
            this.pclass.EnsureOpen();
            this.pclass.readerClosedListeners.Add(listener);
        }

        private readonly OwnCacheKeyMultiReader pclass;
        public AnonymousCacheHelper(OwnCacheKeyMultiReader pclass)
        {
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// Sole constructor.
    /// </summary>
    public OwnCacheKeyMultiReader(params IndexReader[] subReaders) : base(subReaders)
    {
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return cacheHelper;
    }

    protected override void NotifyReaderClosedListeners()
    {
        lock (readerClosedListeners)
        {
            IOUtils.ApplyToAll(readerClosedListeners, ((l) => l.OnClose(cacheHelper.GetKey())));
        }
    }
}