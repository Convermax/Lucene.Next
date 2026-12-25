using System.Text;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Expert: A ScoreDoc which also contains information about how to sort the referenced document. In
/// addition to the document number and score, this object contains an array of values for the
/// document from the field(s) used to sort. For example, if the sort criteria was to sort by fields
/// "a", "b" then "c", the <c>fields</c> object array will have three elements, corresponding
/// respectively to the term values for the document in fields "a", "b" and "c". The class of each
/// element in the array will be either Integer, Float or String depending on the type of values in
/// the terms of each field.
/// </para>
/// <para>
/// Created: Feb 11, 2004 1:23:38 PM
/// </para>
/// </summary>
/// <remarks>Since: lucene 1.4</remarks>
/// <seealso cref="ScoreDoc"/>
/// <seealso cref="TopFieldDocs"/>
public class FieldDoc : ScoreDoc
{
    /// <summary>
    /// Expert: The values which are used to sort the referenced document. The order of these will
    /// match the original sort criteria given by a Sort object. Each Object will have been returned
    /// from the <c>value</c> method corresponding FieldComparator used to sort this field.
    /// </summary>
    /// <seealso cref="Sort"/>
    /// <seealso cref="IndexSearcher.Search(Query, int, Sort)"/>
    public Array Fields;
    /// <summary>
    /// Expert: Creates one of these objects with empty sort information.
    /// </summary>
    public FieldDoc(int doc, float score) : base(doc, score)
    {
    }

    /// <summary>
    /// Expert: Creates one of these objects with the given sort information.
    /// </summary>
    public FieldDoc(int doc, float score, Array fields) : base(doc, score)
    {
        this.Fields = fields;
    }

    /// <summary>
    /// Expert: Creates one of these objects with the given sort information.
    /// </summary>
    public FieldDoc(int doc, float score, object[] fields, int shardIndex) : base(doc, score, shardIndex)
    {
        this.Fields = fields;
    }

    // A convenience method for debugging.
    public override string ToString()
    {
        // super.toString returns the doc and score information, so just add the
        // fields information
        StringBuilder sb = new StringBuilder(base.ToString());
        sb.Append(" fields=");
        sb.Append(Arrays.ToString(Fields));
        return sb.ToString();
    }
}
