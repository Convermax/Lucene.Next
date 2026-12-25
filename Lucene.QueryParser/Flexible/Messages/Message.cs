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

namespace Lucene.QueryParsers.Flexible.Messages;

/// <summary>
/// Message Interface for a lazy loading. For Native Language Support (NLS), system of software
/// internationalization.
/// </summary>
public interface IMessage
{
    string Key { get; }
    object[] Arguments { get; }
    string LocalizedMessage { get; }
    string GetLocalizedMessage(Locale locale);
}
