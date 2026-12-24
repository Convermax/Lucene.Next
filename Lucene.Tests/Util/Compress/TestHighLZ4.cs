namespace Lucene.Util.Compress;

public class TestHighLZ4 : LZ4TestCase
{
    protected override Lucene.Util.Compress.LZ4.HashTable NewHashTable()
    {
        LZ4.HashTable hashTable = new LZ4.HighCompressionHashTable();
        return new AssertingHashTable(hashTable);
    }
}
