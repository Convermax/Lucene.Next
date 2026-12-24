using Lucene.Document;
using static Lucene.Document.DateTools;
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
