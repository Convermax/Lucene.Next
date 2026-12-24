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

namespace Lucene.QueryParsers.Flexible.Core.Config;

/// <summary>
/// An instance of this class represents a key that is used to retrieve a value from <see cref="AbstractQueryConfig"/>.
/// </summary>
/// <typeparam name="T">holds the value's type, which is defined in the generic argument.</typeparam>
/// <seealso cref="AbstractQueryConfig"/>
public sealed class ConfigurationKey<T>
{
    private ConfigurationKey()
    {
    }

    /// <summary>
    /// Creates a new instance.
    /// </summary>
    /// <remarks>"&gt;the value's type</remarks>
    /// <returns>a new instance</returns>
    public static ConfigurationKey<T> NewInstance<T>()
    {
        return new ConfigurationKey();
    }
}
