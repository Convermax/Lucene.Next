namespace Lucene.Index;

/// <summary>
/// Subreader slice from a parent composite reader.
/// </summary>
/// <param name="start">Document ID this slice starts from.</param>
/// <param name="length">Number of documents in this slice.</param>
/// <param name="readerIndex">Sub-reader index for this slice.</param>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public record ReaderSlice(int start, int length, int readerIndex)
{
}
