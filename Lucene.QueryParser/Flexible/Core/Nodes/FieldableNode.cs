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

namespace Lucene.Queryparser.Flexible.Core.Nodes;
public interface FieldableNode : QueryNode
{
    /// <summary>
    /// Returns the field associated to the node and every node under it.
    /// </summary>
    /// <returns>the field name</returns>
    CharSequence GetField();
    /// <summary>
    /// Associates the node to a field.
    /// </summary>
    /// <param name = "fieldName">the field name</param>
    void SetField(CharSequence fieldName);
}