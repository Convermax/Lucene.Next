using Lucene.Util;

namespace Lucene.Codecs.UniformSplit;

/// <summary>
/// <para>
/// Term of a block line.
/// </para>
/// <para>
/// Contains the term bytes and the minimal distinguishing prefix (MDP) length of this term.
/// </para>
/// <para>
/// The MDP is the minimal prefix that distinguishes a term from its immediate previous term
/// (terms are alphabetically sorted).
/// </para>
/// <para>
/// The incremental encoding suffix is the suffix starting at the last byte of the MDP
/// (inclusive).
/// </para>
/// <para>
/// Example: For the block
/// </para>
/// <code>
/// client
/// color
/// company
/// companies
/// </code>
/// <para>
/// "color" - MDP is "co" - incremental encoding suffix is "olor". <br/>
/// "company" - MDP is "com" - incremental encoding suffix is "mpany". <br/>
/// "companies" - MDP is "compani" - incremental encoding suffix is "ies".
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class TermBytes : IAccountable
{
    private static readonly long BASE_RAM_USAGE = RamUsageEstimator.ShallowSizeOfInstance(typeof(TermBytes));
    protected int mdpLength;
    protected BytesRef term;
    public TermBytes(int mdpLength, BytesRef term)
    {
        Reset(mdpLength, term);
    }

    public virtual TermBytes Reset(int mdpLength, BytesRef term)
    {
        if (Asserts.Enabled && !(term.length > 0 && mdpLength > 0 || term.length == 0 && mdpLength == 0))
            throw new InvalidOperationException("Inconsistent mdpLength=" + mdpLength + ", term.length=" + term.length);
        if (Asserts.Enabled && !(term.length == 0 || mdpLength <= term.length))
            throw new InvalidOperationException("Too large mdpLength=" + mdpLength + ", term.length=" + term.length);
        if (Asserts.Enabled && !(term.offset == 0))
            throw new InvalidOperationException("term.offset==0");
        this.mdpLength = mdpLength;
        this.term = term;
        return this;
    }

    /// <returns>This term MDP length.</returns>
    /// <seealso cref="TermBytes"/>
    public virtual int GetMdpLength()
    {
        return mdpLength;
    }

    /// <summary>
    /// </summary>
    /// <returns>This term bytes.</returns>
    public virtual BytesRef GetTerm()
    {
        return term;
    }

    /// <returns>The offset of this term incremental encoding suffix.</returns>
    /// <seealso cref="TermBytes"/>
    public virtual int GetSuffixOffset()
    {
        return Math.Max(mdpLength - 1, 0);
    }

    /// <returns>The length of this term incremental encoding suffix.</returns>
    /// <seealso cref="TermBytes"/>
    public virtual int GetSuffixLength()
    {
        return term.length - GetSuffixOffset();
    }

    /// <summary>
    /// <para>
    /// Computes the length of the minimal distinguishing prefix (MDP) between a current term and its
    /// previous term (terms are alphabetically sorted).
    /// </para>
    /// <para>
    /// Example: If previous="car" and current="cartridge", then MDP length is 4. It is the length
    /// of the minimal prefix distinguishing "cartridge" from "car", that is, the length of "cart".
    /// </para>
    /// </summary>
    /// <seealso cref="TermBytes"/>
    public static int ComputeMdpLength(BytesRef previousTerm, BytesRef currentTerm)
    {
        int mdpLength = previousTerm == null ? 1 : StringHelper.SortKeyLength(previousTerm, currentTerm);
        return Math.Min(mdpLength, currentTerm.length);
    }

    public virtual long RamBytesUsed()
    {
        return BASE_RAM_USAGE + RamUsageUtil.RamBytesUsed(term);
    }
}
