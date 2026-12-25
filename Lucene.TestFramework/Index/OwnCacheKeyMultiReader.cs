using Lucene.Index;
using Lucene.Internal.Tests;
using Lucene.Util;

namespace Lucene.Tests.Index;

public sealed class OwnCacheKeyMultiReader : MultiReader
{
    private static readonly IIndexPackageAccess INDEX_PACKAGE_ACCESS = TestSecrets.GetIndexPackageAccess();
    private readonly CopyOnWriteArraySet<IndexReader.ClosedListener> readerClosedListeners = new CopyOnWriteArraySet<ClosedListener>();
    private readonly ICacheHelper cacheHelper;
    private sealed class AnonymousCacheHelper : ICacheHelper
    {
        private readonly IndexReader.CacheKey cacheKey = INDEX_PACKAGE_ACCESS.NewCacheKey();
        public IndexReader.CacheKey GetKey()
        {
            return cacheKey;
        }

        public void AddClosedListener(IndexReader.ClosedListener listener)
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
        cacheHelper = new AnonymousCacheHelper(this);
    }

    public override ICacheHelper GetReaderCacheHelper()
    {
        return cacheHelper;
    }

    protected override void NotifyReaderClosedListeners()
    {
        lock (readerClosedListeners)
        {
            IOUtils.ApplyToAll(readerClosedListeners, (l) => l(cacheHelper.GetKey()));
        }
    }
}
