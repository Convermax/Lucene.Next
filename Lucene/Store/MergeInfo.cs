namespace Lucene.Store;

public record MergeInfo(int totalMaxDoc, long estimatedMergeBytes, bool isExternal, int mergeMaxNumSegments)
{
}
