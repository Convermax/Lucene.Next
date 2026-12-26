namespace Lucene.Facet.Taxonomy;

public class TestLRUHashMap : FacetTestCase
{
    // testLRU() tests that the specified size limit is indeed honored, and
    // the remaining objects in the map are indeed those that have been most
    // recently used
    public virtual void TestLRU()
    {
        LRUHashMap<string, string> lru = new LRUHashMap<string, string>(3);
        AssertEquals(0, lru.Size());
        lru.Put("one", "Hello world");
        AssertEquals(1, lru.Size());
        lru.Put("two", "Hi man");
        AssertEquals(2, lru.Size());
        lru.Put("three", "Bonjour");
        AssertEquals(3, lru.Size());
        lru.Put("four", "Shalom");
        AssertEquals(3, lru.Size());
        AssertNotNull(lru.Get("three"));
        AssertNotNull(lru.Get("two"));
        AssertNotNull(lru.Get("four"));
        AssertNull(lru.Get("one"));
        lru.Put("five", "Yo!");
        AssertEquals(3, lru.Size());
        AssertNull(lru.Get("three")); // three was last used, so it got removed
        AssertNotNull(lru.Get("five"));
        lru.Get("four");
        lru.Put("six", "hi");
        lru.Put("seven", "hey dude");
        AssertEquals(3, lru.Size());
        AssertNull(lru.Get("one"));
        AssertNull(lru.Get("two"));
        AssertNull(lru.Get("three"));
        AssertNotNull(lru.Get("four"));
        AssertNull(lru.Get("five"));
        AssertNotNull(lru.Get("six"));
        AssertNotNull(lru.Get("seven"));
    }
}
