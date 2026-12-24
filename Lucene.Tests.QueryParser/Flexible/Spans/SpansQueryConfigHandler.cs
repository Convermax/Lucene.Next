using Lucene.QueryParsers.Flexible.Core.Config;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.QueryParsers.Flexible.Spans;

public class SpansQueryConfigHandler : QueryConfigHandler
{
    public static readonly ConfigurationKey<string> UNIQUE_FIELD = ConfigurationKey.NewInstance();
    public SpansQueryConfigHandler()
    {
    }

    public override FieldConfig GetFieldConfig(string fieldName)
    {
        // there is no field configuration, always return null
        return null;
    }
}
