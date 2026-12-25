using Lucene.Util;

namespace Lucene.Queries.Payloads;

/// <summary>
/// Defines an interface for testing if two payloads should be consider to match
/// </summary>
public interface IPayloadMatcher
{
    /// <summary>
    /// This method tests if two BytesRef match.
    /// </summary>
    /// <param name = "source">left side of the compare</param>
    /// <param name = "payload">right side of the compare</param>
    /// <returns>true if the BytesRefs are matching, otherwise false.</returns>
    bool ComparePayload(BytesRef source, BytesRef payload);
}
