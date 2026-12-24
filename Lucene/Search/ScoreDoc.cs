namespace Lucene.Search;

/// <summary>
/// Holds one hit in <see cref="TopDocs"/>.
/// </summary>
public class ScoreDoc
{
    /// <summary>
    /// The score of this document for the query.
    /// </summary>
    public float score;
    /// <summary>
    /// A hit document's number.
    /// </summary>
    /// <seealso cref="Lucene.Index.StoredFields.Document(int)"/>
    public int doc;
    /// <summary>
    /// Only set by <see cref="TopDocs.Merge(int, TopDocs[])"/>
    /// </summary>
    public int shardIndex;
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
        this.doc = doc;
        this.score = score;
        this.shardIndex = shardIndex;
    }

    // A convenience method for debugging.
    public override string ToString()
    {
        return "doc=" + doc + " score=" + JavaText.Format(score) + " shardIndex=" + shardIndex;
    }

    /// <summary>
    /// Utility comparator that sorts by score descending, then by docId ascending
    /// </summary>
    public static readonly IComparer<ScoreDoc> COMPARATOR = WrapperUtils.Create<ScoreDoc>((a, b) =>
    {
        if (a.score > b.score)
        {
            return -1;
        }
        else if (a.score < b.score)
        {
            return 1;
        }
        else
        {
            return a.doc - b.doc;
        }
    });
}
