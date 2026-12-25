using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// This class tracks the number and position / offset parameters of terms being added to the index.
/// The information collected in this class is also used to calculate the normalization factor for a
/// field.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class FieldInvertState
{
    internal readonly int indexCreatedVersionMajor;
    internal readonly string name;
    internal readonly IndexOptions indexOptions;
    internal int position;
    internal int length;
    internal int numOverlap;
    internal int offset;
    internal int maxTermFrequency;
    internal int uniqueTermCount;
    // we must track these across field instances (multi-valued case)
    internal int lastStartOffset = 0;
    internal int lastPosition = 0;
    internal AttributeSource attributeSource;
    internal IOffsetAttribute offsetAttribute;
    internal IPositionIncrementAttribute posIncrAttribute;
    internal IPayloadAttribute payloadAttribute;
    internal ITermToBytesRefAttribute termAttribute;
    internal ITermFrequencyAttribute termFreqAttribute;
    /// <summary>
    /// Creates {code FieldInvertState} for the specified field name.
    /// </summary>
    public FieldInvertState(int indexCreatedVersionMajor, string name, IndexOptions indexOptions)
    {
        this.indexCreatedVersionMajor = indexCreatedVersionMajor;
        this.name = name;
        this.indexOptions = indexOptions;
    }

    /// <summary>
    /// Creates {code FieldInvertState} for the specified field name and values for all fields.
    /// </summary>
    public FieldInvertState(int indexCreatedVersionMajor, string name, IndexOptions indexOptions, int position, int length, int numOverlap, int offset, int maxTermFrequency, int uniqueTermCount) : this(indexCreatedVersionMajor, name, indexOptions)
    {
        this.position = position;
        this.length = length;
        this.numOverlap = numOverlap;
        this.offset = offset;
        this.maxTermFrequency = maxTermFrequency;
        this.uniqueTermCount = uniqueTermCount;
    }

    /// <summary>
    /// Re-initialize the state
    /// </summary>
    internal void Reset()
    {
        position = -1;
        length = 0;
        numOverlap = 0;
        offset = 0;
        maxTermFrequency = 0;
        uniqueTermCount = 0;
        lastStartOffset = 0;
        lastPosition = 0;
    }

    // TODO: better name?
    /// <summary>
    /// Sets attributeSource to a new instance.
    /// </summary>
    internal void SetAttributeSource(AttributeSource attributeSource)
    {
        if (this.attributeSource != attributeSource)
        {
            this.attributeSource = attributeSource;
            if (attributeSource == null)
            {
                termAttribute = null;
                termFreqAttribute = null;
                posIncrAttribute = null;
                offsetAttribute = null;
                payloadAttribute = null;
            }
            else
            {
                termAttribute = attributeSource.GetAttribute<ITermToBytesRefAttribute>(typeof(ITermToBytesRefAttribute));
                termFreqAttribute = attributeSource.AddAttribute<ITermFrequencyAttribute>(typeof(ITermFrequencyAttribute));
                posIncrAttribute = attributeSource.AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
                offsetAttribute = attributeSource.AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
                payloadAttribute = attributeSource.GetAttribute<IPayloadAttribute>(typeof(IPayloadAttribute));
            }
        }
    }

    /// <summary>
    /// Get the last processed term position.
    /// </summary>
    /// <returns>the position</returns>
    public int GetPosition()
    {
        return position;
    }

    /// <summary>
    /// Get total number of terms in this field.
    /// </summary>
    /// <returns>the length</returns>
    public int GetLength()
    {
        return length;
    }

    /// <summary>
    /// Set length value.
    /// </summary>
    public void SetLength(int length)
    {
        this.length = length;
    }

    /// <summary>
    /// Get the number of terms with <c>positionIncrement == 0</c>.
    /// </summary>
    /// <returns>the numOverlap</returns>
    public int GetNumOverlap()
    {
        return numOverlap;
    }

    /// <summary>
    /// Set number of terms with <c>positionIncrement == 0</c>.
    /// </summary>
    public void SetNumOverlap(int numOverlap)
    {
        this.numOverlap = numOverlap;
    }

    /// <summary>
    /// Get end offset of the last processed term.
    /// </summary>
    /// <returns>the offset</returns>
    public int GetOffset()
    {
        return offset;
    }

    /// <summary>
    /// Get the maximum term-frequency encountered for any term in the field. A field containing "the
    /// quick brown fox jumps over the lazy dog" would have a value of 2, because "the" appears twice.
    /// </summary>
    public int GetMaxTermFrequency()
    {
        return maxTermFrequency;
    }

    /// <summary>
    /// Return the number of unique terms encountered in this field.
    /// </summary>
    public int GetUniqueTermCount()
    {
        return uniqueTermCount;
    }

    /// <summary>
    /// Returns the <see cref="AttributeSource"/> from the <see cref="Lucene.Analysis.TokenStream"/> that provided the indexed
    /// tokens for this field.
    /// </summary>
    public AttributeSource GetAttributeSource()
    {
        return attributeSource;
    }

    /// <summary>
    /// Return the field's name
    /// </summary>
    public string GetName()
    {
        return name;
    }

    /// <summary>
    /// Return the version that was used to create the index, or 6 if it was created before 7.0.
    /// </summary>
    public int GetIndexCreatedVersionMajor()
    {
        return indexCreatedVersionMajor;
    }

    /// <summary>
    /// Get the index options for this field
    /// </summary>
    public IndexOptions GetIndexOptions()
    {
        return indexOptions;
    }
}
