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

public class FieldDateResolutionFCListener : FieldConfigListener
{
    private readonly QueryConfigHandler config;
    public FieldDateResolutionFCListener(QueryConfigHandler config)
    {
        this.config = config;
    }

    public virtual void BuildFieldConfig(FieldConfig fieldConfig)
    {
        DateTools.Resolution dateRes = null;
        Dictionary<ICharSequence, DateTools.Resolution> dateResMap = this.config[ConfigurationKeys.FIELD_DATE_RESOLUTION_MAP];
        if (dateResMap != null)
        {
            dateRes = dateResMap[fieldConfig.GetField()];
        }

        if (dateRes == null)
        {
            dateRes = this.config[ConfigurationKeys.DATE_RESOLUTION];
        }

        if (dateRes != null)
        {
            fieldConfig[ConfigurationKeys.DATE_RESOLUTION] = dateRes;
        }
    }
}
