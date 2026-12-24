using J2N;
using Lucene.Search;

namespace Lucene.Index;

public record LeafMetaData(int createdVersionMajor, Lucene.Util.Version minVersion, Sort sort, bool hasBlocks) : ValidatedRecord
{
    /// <summary>
    /// Expert: Sole constructor. Public for use by custom {@link LeafReader} impls.
    /// </summary>
    protected override void Validate()
    {
        if (createdVersionMajor > Util.Version.LATEST.major)
        {
            throw new ArgumentException("createdVersionMajor is in the future: " + createdVersionMajor);
        }

        if (createdVersionMajor < 6)
        {
            throw new ArgumentException("createdVersionMajor must be >= 6, got: " + createdVersionMajor);
        }

        if (createdVersionMajor >= 7 && minVersion == null)
        {
            throw new ArgumentException("minVersion must be set when createdVersionMajor is >= 7");
        }
    }
}
