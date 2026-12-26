namespace Lucene.Facet.Taxonomy.WriterCache;

public class TestLruTaxonomyWriterCache : FacetTestCase
{
    public virtual void TestDefaultLRUTypeIsCollisionSafe()
    {
        // These labels are clearly different, but have identical longHashCodes.
        // Note that these labels are clearly contrived. We did encounter
        // collisions in actual production data, but we aren't allowed to publish
        // those.
        FacetLabel a = new FacetLabel("\0", "\u0003\uFFE2");
        FacetLabel b = new FacetLabel("\u0001", "\0");
        // If this fails, then the longHashCode implementation has changed. This
        // cannot prevent collisions. (All hashes must allow for collisions.) It
        // will however stop the rest of this test from making sense. To fix, find
        // new colliding labels, or make a subclass of FacetLabel that produces
        // collisions.
        AssertEquals(a.LongHashCode(), b.LongHashCode());
        // Make a cache with capacity > 2 so both our labels will fit. Don't
        // specify an LRUType, since we want to check if the default is
        // collision-safe.
        LruTaxonomyWriterCache cache = new LruTaxonomyWriterCache(10);
        cache.Put(a, 0);
        cache.Put(b, 1);
        AssertEquals(cache.Get(a), 0);
        AssertEquals(cache.Get(b), 1);
    }
}
