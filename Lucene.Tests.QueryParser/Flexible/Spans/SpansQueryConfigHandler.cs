using Lucene.QueryParsers.Flexible.Core.Config;

namespace Lucene.QueryParsers.Flexible.Spans;

public class SpansQueryConfigHandler : QueryConfigHandler
{
    public static readonly ConfigurationKey<string> UniqueField = ConfigurationKey.NewInstance<string>();
    public SpansQueryConfigHandler()
    {
    }

    public override FieldConfig GetFieldConfig(string fieldName)
    {
        // there is no field configuration, always return null
        return null;
    }
}
