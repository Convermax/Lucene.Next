using Lucene.Index;

namespace Lucene.Search.UHighlight;

/// <summary>
/// FieldOffsetStrategy that combines offsets from multiple fields. Used to highlight a single field
/// based on matches from multiple fields.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class MultiFieldsOffsetStrategy : FieldOffsetStrategy
{
    private readonly IList<FieldOffsetStrategy> fieldsOffsetStrategies;

    public MultiFieldsOffsetStrategy(IList<FieldOffsetStrategy> fieldsOffsetStrategies) : base(null)
    {
        this.fieldsOffsetStrategies = fieldsOffsetStrategies;
    }

    public override string Field
    {
        get
        {
            throw new InvalidOperationException("MultiFieldsOffsetStrategy does not have a single field.");
        }
    }

    public override UnifiedHighlighter.OffsetSource OffsetSource => fieldsOffsetStrategies[0].OffsetSource;

    public override OffsetsEnum GetOffsetsEnum(LeafReader reader, int docId, string content)
    {
        IList<OffsetsEnum> fieldsOffsetsEnums = new List<OffsetsEnum>(fieldsOffsetStrategies.Count);
        foreach (FieldOffsetStrategy fieldOffsetStrategy in fieldsOffsetStrategies)
        {
            OffsetsEnum offsetsEnum = fieldOffsetStrategy.GetOffsetsEnum(reader, docId, content);
            if (offsetsEnum != OffsetsEnum.Empty)
            {
                fieldsOffsetsEnums.Add(offsetsEnum);
            }
        }

        return new OffsetsEnum.MultiOffsetsEnum(fieldsOffsetsEnums);
    }
}
