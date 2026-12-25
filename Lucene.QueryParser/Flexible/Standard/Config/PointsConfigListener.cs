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
/// This listener is used to listen to <see cref="FieldConfig"/> requests in <see cref="QueryConfigHandler"/> and
/// add <c>ConfigurationKeys.POINTS_CONFIG</c> based on the <c>ConfigurationKeys.POINTS_CONFIG_MAP</c> set in the <see cref="QueryConfigHandler"/>.
/// </summary>
/// <remarks>
/// <para>See <c>ConfigurationKeys.POINTS_CONFIG</c></para>
/// <para>See <c>ConfigurationKeys.POINTS_CONFIG_MAP</c></para>
/// </remarks>
/// <seealso cref="PointsConfig"/>
/// <seealso cref="QueryConfigHandler"/>
public class PointsConfigListener : IFieldConfigListener
{
    private readonly QueryConfigHandler config;
    /// <summary>
    /// Constructs a <see cref="PointsConfigListener"/> object using the given <see cref="QueryConfigHandler"/>.
    /// </summary>
    /// <param name="config">the <see cref="QueryConfigHandler"/> it will listen too</param>
    public PointsConfigListener(QueryConfigHandler config)
    {
        if (config == null)
        {
            throw new ArgumentException("config must not be null!");
        }

        this.config = config;
    }

    public virtual void BuildFieldConfig(FieldConfig fieldConfig)
    {
        Dictionary<string, PointsConfig> pointsConfigMap = config[ConfigurationKeys.POINTS_CONFIG_MAP];
        if (pointsConfigMap != null)
        {
            PointsConfig pointsConfig = pointsConfigMap[fieldConfig.GetField()];
            if (pointsConfig != null)
            {
                fieldConfig[ConfigurationKeys.POINTS_CONFIG] = pointsConfig;
            }
        }
    }
}
