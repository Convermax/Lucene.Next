namespace Lucene.Search;

/// <summary>
/// Holds one hit in <see cref="TopDocs"/>.
/// </summary>
public class ScoreDoc
{
    /// <summary>
    /// The score of this document for the query.
    /// </summary>
    public float Score;
    /// <summary>
    /// A hit document's number.
    /// </summary>
    /// <seealso cref="Lucene.Index.StoredFields.GetDocument(int)"/>
    public int Doc;
    /// <summary>
    /// Only set by <see cref="TopDocs.Merge(int, TopDocs[])"/>
    /// </summary>
    public int ShardIndex;
    /// <summary>
    /// Constructs a ScoreDoc.
    /// </summary>
    public ScoreDoc(int doc, float score) : this(doc, score, -1)
    {
    }

    /// <summary>
    /// Constructs a ScoreDoc.
    /// </summary>
    public ScoreDoc(int doc, float score, int shardIndex)
    {
        this.Doc = doc;
        this.Score = score;
        this.ShardIndex = shardIndex;
    }

    // A convenience method for debugging.
    public override string ToString()
    {
        return "doc=" + Doc + " score=" + JavaText.Format(Score) + " shardIndex=" + ShardIndex;
    }

    /// <summary>
    /// Utility comparator that sorts by score descending, then by docId ascending
    /// </summary>
    public static readonly IComparer<ScoreDoc> Comparator = WrapperUtils.Create<ScoreDoc>((a, b) =>
    {
        if (a.Score > b.Score)
        {
            return -1;
        }
        else if (a.Score < b.Score)
        {
            return 1;
        }
        else
        {
            return a.Doc - b.Doc;
        }
    });
}
