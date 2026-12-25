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
/// This interface should be implemented by classes that wants to listen for field configuration
/// requests. The implementation receives a <see cref="FieldConfig"/> object and may add/change its
/// configuration.
/// </summary>
/// <seealso cref="FieldConfig"/>
/// <seealso cref="QueryConfigHandler"/>
public interface IFieldConfigListener
{
    /// <summary>
    /// This method is called ever time a field configuration is requested.
    /// </summary>
    /// <param name = "fieldConfig">the field configuration requested, should never be null</param>
    void BuildFieldConfig(FieldConfig fieldConfig);
}
