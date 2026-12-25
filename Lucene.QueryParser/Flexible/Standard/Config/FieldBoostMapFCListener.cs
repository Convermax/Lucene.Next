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
/// This listener listens for every field configuration request and assign a <c>ConfigurationKeys.BOOST</c> to the equivalent <see cref="FieldConfig"/> based on a defined map: fieldName
/// -&gt; boostValue stored in <c>ConfigurationKeys.FIELD_BOOST_MAP</c>.
/// </summary>
/// <remarks>
/// <para>See <c>ConfigurationKeys.FIELD_BOOST_MAP</c></para>
/// <para>See <c>ConfigurationKeys.BOOST</c></para>
/// </remarks>
/// <seealso cref="FieldConfig"/>
/// <seealso cref="IFieldConfigListener"/>
public class FieldBoostMapFCListener : IFieldConfigListener
{
    private readonly QueryConfigHandler config;
    public FieldBoostMapFCListener(QueryConfigHandler config)
    {
        this.config = config;
    }

    public virtual void BuildFieldConfig(FieldConfig fieldConfig)
    {
        Dictionary<string, float> fieldBoostMap = this.config[ConfigurationKeys.FIELD_BOOST_MAP];
        if (fieldBoostMap != null)
        {
            float boost = fieldBoostMap[fieldConfig.GetField()];
            if (boost != null)
            {
                fieldConfig[ConfigurationKeys.BOOST] = boost;
            }
        }
    }
}
