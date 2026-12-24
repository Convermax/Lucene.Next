using Lucene.Queryparser.Flexible.Core.Config;
using static Lucene.Queryparser.Flexible.Standard.Config.StandardQueryConfigHandler;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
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

namespace Lucene.Queryparser.Flexible.Standard.Config;

public class PointsConfigListener : FieldConfigListener
{
    private readonly QueryConfigHandler config;
    /// <summary>
    /// Constructs a {@link PointsConfigListener} object using the given {@link QueryConfigHandler}.
    /// </summary>
    /// <param name = "config">the {@link QueryConfigHandler} it will listen too</param>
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
