using Lucene.Util;

namespace Lucene.QueryParsers.Flexible.Spans;

public interface IUniqueFieldAttribute : IAttribute
{
    void SetUniqueField(ICharSequence uniqueField);
    ICharSequence GetUniqueField();
}
