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
/// <para>
/// Interface that exceptions should implement to support lazy loading of messages.
/// </para>
/// <para>
/// For Native Language Support (NLS), system of software internationalization.
/// </para>
/// <para>
/// This Interface should be implemented by all exceptions that require translation
/// </para>
/// </summary>
public interface INLSException
{
    /// <summary>
    /// </summary>
    /// <returns>a instance of a class that implements the Message interface</returns>
    IMessage MessageObject { get; }
}
