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

/// <summary>
/// Interface for a node that has text as a <see cref="ICharSequence"/>
/// </summary>
public interface ITextableQueryNode
{
    ICharSequence GetText();
    void SetText(ICharSequence text);
}
