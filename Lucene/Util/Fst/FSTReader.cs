using Lucene.Store;

namespace Lucene.Util.Fst;

public interface FSTReader : Accountable
{
    /// <summary>
    /// Get the reverse BytesReader for this FST
    /// </summary>
    /// <returns>the reverse BytesReader</returns>
    FST.BytesReader GetReverseBytesReader();
    /// <summary>
    /// Write this FST to another DataOutput
    /// </summary>
    /// <param name = "out">the DataOutput</param>
    /// <exception cref = "IOException">if exception occurred during writing</exception>
    void WriteTo(DataOutput @out);
}
