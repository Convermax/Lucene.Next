using J2N;
using Lucene.Index;
using Lucene.Internal.Tests;
using Lucene.Util;

namespace Lucene.Tests.Index;

public sealed class OwnCacheKeyMultiReader : MultiReader
{
    private static readonly IndexPackageAccess INDEX_PACKAGE_ACCESS = TestSecrets.GetIndexPackageAccess();
    private readonly CopyOnWriteArraySet<Lucene.Index.IndexReader.ClosedListener> readerClosedListeners = new CopyOnWriteArraySet<ClosedListener>();
    private readonly CacheHelper cacheHelper;
    private sealed class AnonymousCacheHelper : CacheHelper
    {
        private readonly Lucene.Index.IndexReader.CacheKey cacheKey = INDEX_PACKAGE_ACCESS.NewCacheKey();
        public Lucene.Index.IndexReader.CacheKey GetKey()
        {
            return cacheKey;
        }

        public void AddClosedListener(Lucene.Index.IndexReader.ClosedListener listener)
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

    public override CacheHelper GetReaderCacheHelper()
    {
        return cacheHelper;
    }

    protected override void NotifyReaderClosedListeners()
    {
        lock (readerClosedListeners)
        {
            IOUtils.ApplyToAll(readerClosedListeners, ((l) => l(cacheHelper.GetKey())));
        }
    }
}
