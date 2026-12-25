using Lucene.QueryParsers.Flexible.Core.Nodes;

namespace Lucene.QueryParsers.Flexible.Core.Parser;

/// <summary>
/// A parser needs to implement <see cref="ISyntaxParser"/> interface
/// </summary>
public interface ISyntaxParser
{
    /// <summary>
    /// </summary>
    /// <param name="query">- query data to be parsed</param>
    /// <param name="field">- default field name</param>
    /// <returns>QueryNode tree</returns>
    IQueryNode Parse(ICharSequence query, ICharSequence field);
}
