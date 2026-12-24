using Lucene.Util;

namespace Lucene.Queries.Payloads;

public interface PayloadMatcher
{
    /// <summary>
    /// This method tests if two BytesRef match.
    /// </summary>
    /// <param name = "source">left side of the compare</param>
    /// <param name = "payload">right side of the compare</param>
    /// <returns>true if the BytesRefs are matching, otherwise false.</returns>
    bool ComparePayload(BytesRef source, BytesRef payload);
}
