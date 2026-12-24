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

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

public interface FieldableNode : QueryNode
{
    /// <summary>
    /// </summary>
    /// <returns>name of the filed associated to the node and every node under it</returns>
    CharSequence GetField();
    /// <summary>
    /// Associates the node to a field.
    /// </summary>
    /// <param name = "fieldName">the field name</param>
    void SetField(ICharSequence fieldName);
}
