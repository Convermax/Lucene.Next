using Lucene.Util;

namespace Lucene.Search.Suggest.Tst;

/// <summary>
/// The class creates a TST node.
/// </summary>
public class TernaryTreeNode
{
    /// <summary>
    /// Creates a new empty node
    /// </summary>
    public TernaryTreeNode()
    {
    }

    /// <summary>
    /// the character stored by a node.
    /// </summary>
    internal char splitchar;

    /// <summary>
    /// a reference object to the node containing character smaller than this node's character.
    /// </summary>
    internal TernaryTreeNode loKid;

    /// <summary>
    /// a reference object to the node containing character next to this node's character as occurring
    /// in the inserted token.
    /// </summary>
    internal TernaryTreeNode eqKid;

    /// <summary>
    /// a reference object to the node containing character higher than this node's character.
    /// </summary>
    internal TernaryTreeNode hiKid;

    /// <summary>
    /// used by leaf nodes to store the complete tokens to be added to suggest list while
    /// auto-completing the prefix.
    /// </summary>
    internal string token;

    internal object val;

    internal virtual long SizeInBytes()
    {
        long mem = RamUsageEstimator.ShallowSizeOf(this);
        if (loKid != null)
        {
            mem += loKid.SizeInBytes();
        }

        if (eqKid != null)
        {
            mem += eqKid.SizeInBytes();
        }

        if (hiKid != null)
        {
            mem += hiKid.SizeInBytes();
        }

        if (token != null)
        {
            mem += RamUsageEstimator.ShallowSizeOf(token) + RamUsageEstimator.NumBytesArrayHeader + sizeof(char) * (long)token.Length;
        }

        mem += RamUsageEstimator.ShallowSizeOf(val);
        return mem;
    }
}
