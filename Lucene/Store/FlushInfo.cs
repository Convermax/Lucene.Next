namespace Lucene.Store;

public record FlushInfo(int numDocs, long estimatedSegmentSize)
{
}
