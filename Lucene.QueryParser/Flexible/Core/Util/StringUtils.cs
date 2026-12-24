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

namespace Lucene.QueryParsers.Flexible.Core.Util;

/// <summary>
/// String manipulation routines
/// </summary>
public sealed class StringUtils
{
    public static string ToString(object obj)
    {
        if (obj != null)
        {
            return obj.ToString();
        }
        else
        {
            return null;
        }
    }
}
