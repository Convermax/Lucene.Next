namespace Lucene.Search.MatchHighlight;

/// <summary>
/// A per-field supplier of <see cref="IOffsetsRetrievalStrategy"/>.
/// </summary>
public delegate IOffsetsRetrievalStrategy IOffsetsRetrievalStrategySupplier(string field);
