using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.Util;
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

namespace Lucene.QueryParsers.Flexible.Spans;

public interface IUniqueFieldAttribute : Lucene.Util.IAttribute
{
    void SetUniqueField(CharSequence uniqueField);
    CharSequence GetUniqueField();
}
