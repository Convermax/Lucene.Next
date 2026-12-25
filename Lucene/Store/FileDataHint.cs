namespace Lucene.Store;

/// <summary>
/// Hints on the type of data stored in the file
/// </summary>
public enum FileDataHint
{
    /// <summary>
    /// The file contains postings data
    /// </summary>
    Postings,
    /// <summary>
    /// The file contains vector data for kNN search
    /// </summary>
    KnnVectors
}
