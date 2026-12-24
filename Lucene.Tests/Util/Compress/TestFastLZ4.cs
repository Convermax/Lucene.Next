namespace Lucene.Util.Compress;

public class TestFastLZ4 : LZ4TestCase
{
    protected override Lucene.Util.Compress.LZ4.HashTable NewHashTable()
    {
        LZ4.HashTable hashTable = new LZ4.FastCompressionHashTable();
        return new AssertingHashTable(hashTable);
    }
}
