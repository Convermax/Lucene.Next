namespace Lucene.Codecs.UniformSplit.SharedTerms;

/// <summary>
/// Pair of <see cref="Lucene.Codecs.UniformSplit.FieldMetadata"/> and <see cref="Lucene.Codecs.BlockTermState"/> for a specific field.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public record FieldMetadataTermState(FieldMetadata fieldMetadata, BlockTermState state)
{
}
