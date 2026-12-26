using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Util;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes;

/// <summary>
/// A <see cref="PrefixWildcardQueryNode"/> represents wildcardquery that matches abc* or *. This does not
/// apply to phrases, this is a special case on the original lucene parser. TODO: refactor the code
/// to remove this special case from the parser. and probably do it on a Processor
/// </summary>
public class PrefixWildcardQueryNode : WildcardQueryNode
{
    /// <summary>
    /// </summary>
    /// <param name="field">- field name</param>
    /// <param name="text">- value including the wildcard</param>
    /// <param name="begin">- position in the query string</param>
    /// <param name="end">- position in the query string</param>
    public PrefixWildcardQueryNode(string field, string text, int begin, int end) : base(field, text, begin, end)
    {
    }

    public PrefixWildcardQueryNode(string field, UnescapedCharSequence text, int begin, int end) : base(field, text, begin, end)
    {
    }

    public PrefixWildcardQueryNode(FieldQueryNode fqn) : base(fqn)
    {
    }

    public override string ToString()
    {
        return "<prefixWildcard field='" + this.field + "' term='" + this.text + "'/>";
    }

    public override PrefixWildcardQueryNode CloneTree()
    {
        PrefixWildcardQueryNode clone = (PrefixWildcardQueryNode)(base.CloneTree());
        return clone;
    }
}
