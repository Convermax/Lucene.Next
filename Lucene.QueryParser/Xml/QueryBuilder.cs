using Lucene.Search;
using Org.W3c.Dom;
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
/// Implemented by objects that produce Lucene Query objects from XML streams. Implementations are
/// expected to be thread-safe so that they can be used to simultaneously parse multiple XML
/// documents.
/// </summary>
public interface IQueryBuilder
{
    Query GetQuery(Element e);
}
