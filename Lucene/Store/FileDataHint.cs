namespace Lucene.Store;

public enum FileDataHint
{
    /// <summary>
    /// The file contains postings data
    /// </summary>
    POSTINGS,
    /// <summary>
    /// The file contains vector data for kNN search
    /// </summary>
    KNN_VECTORS
}
