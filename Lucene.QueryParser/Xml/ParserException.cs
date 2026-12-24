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

namespace Lucene.QueryParsers.Xml;

/// <summary>
/// Thrown when the xml queryparser encounters invalid syntax/configuration.
/// </summary>
public class ParserException : Exception
{
    public ParserException() : base()
    {
    }

    public ParserException(string message) : base(message)
    {
    }

    public ParserException(string message, Exception cause) : base(message, cause)
    {
    }

    public ParserException(Exception cause) : base(cause)
    {
    }
}
