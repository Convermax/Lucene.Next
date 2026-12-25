using Lucene.Documents;
using static Lucene.Documents.DateTools;
using Lucene.QueryParsers.Flexible.Core.Config;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;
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

namespace Lucene.QueryParsers.Flexible.Standard.Config;

/// <summary>
/// This listener listens for every field configuration request and assign a <c>ConfigurationKeys.DateResolution</c> to the equivalent <see cref="FieldConfig"/> based on a defined map:
/// fieldName -&gt; <see cref="Resolution"/> stored in <c>ConfigurationKeys.FieldDateResolutionMap</c>.
/// </summary>
/// <remarks>
/// <para>See <c>ConfigurationKeys.DateResolution</c></para>
/// <para>See <c>ConfigurationKeys.FieldDateResolutionMap</c></para>
/// </remarks>
/// <seealso cref="FieldConfig"/>
/// <seealso cref="IFieldConfigListener"/>
public class FieldDateResolutionFCListener : IFieldConfigListener
{
    private readonly QueryConfigHandler config;
    public FieldDateResolutionFCListener(QueryConfigHandler config)
    {
        this.config = config;
    }

    public virtual void BuildFieldConfig(FieldConfig fieldConfig)
    {
        DateTools.Resolution dateRes = null;
        Dictionary<ICharSequence, DateTools.Resolution> dateResMap = this.config[ConfigurationKeys.FieldDateResolutionMap];
        if (dateResMap != null)
        {
            dateRes = dateResMap[fieldConfig.GetField()];
        }

        if (dateRes == null)
        {
            dateRes = this.config[ConfigurationKeys.DateResolution];
        }

        if (dateRes != null)
        {
            fieldConfig[ConfigurationKeys.DateResolution] = dateRes;
        }
    }
}
