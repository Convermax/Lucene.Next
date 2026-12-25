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

    /// <summary>
    /// Get the last processed term position.
    /// </summary>
    /// <returns>the position</returns>
    public int Position => position;

    /// <summary>
    /// Gets or sets length value.
    /// </summary>
    public int Length
    {
        get => length;
        set => this.length = value;
    }

    /// <summary>
    /// Gets or sets number of terms with <c>positionIncrement == 0</c>.
    /// </summary>
    public int NumOverlap
    {
        get => numOverlap;
        set => this.numOverlap = value;
    }

    /// <summary>
    /// Get end offset of the last processed term.
    /// </summary>
    /// <returns>the offset</returns>
    public int Offset => offset;

    /// <summary>
    /// Get the maximum term-frequency encountered for any term in the field. A field containing "the
    /// quick brown fox jumps over the lazy dog" would have a value of 2, because "the" appears twice.
    /// </summary>
    public int MaxTermFrequency => maxTermFrequency;

    /// <summary>
    /// Return the number of unique terms encountered in this field.
    /// </summary>
    public int UniqueTermCount => uniqueTermCount;

    /// <summary>
    /// Gets or sets attributeSource to a new instance.
    /// </summary>
    public AttributeSource AttributeSource
    {
        get => attributeSource;
        internal set
        {
            if (this.attributeSource != value)
            {
                this.attributeSource = value;
                if (value == null)
                {
                    termAttribute = null;
                    termFreqAttribute = null;
                    posIncrAttribute = null;
                    offsetAttribute = null;
                    payloadAttribute = null;
                }
                else
                {
                    termAttribute = value.GetAttribute<ITermToBytesRefAttribute>(typeof(ITermToBytesRefAttribute));
                    termFreqAttribute = value.AddAttribute<ITermFrequencyAttribute>(typeof(ITermFrequencyAttribute));
                    posIncrAttribute = value.AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
                    offsetAttribute = value.AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
                    payloadAttribute = value.GetAttribute<IPayloadAttribute>(typeof(IPayloadAttribute));
                }
            }
        }
    }

    /// <summary>
    /// Return the field's name
    /// </summary>
    public string Name => name;

    /// <summary>
    /// Return the version that was used to create the index, or 6 if it was created before 7.0.
    /// </summary>
    public int IndexCreatedVersionMajor => indexCreatedVersionMajor;

    /// <summary>
    /// Get the index options for this field
    /// </summary>
    public IndexOptions IndexOptions => indexOptions;
}
