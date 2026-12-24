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

public class FieldBoostMapFCListener : FieldConfigListener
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
