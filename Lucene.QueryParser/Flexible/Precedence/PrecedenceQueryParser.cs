using Lucene.Analysis;
using Lucene.QueryParsers.Flexible.Precedence.Processors;
using Lucene.QueryParsers.Flexible.Standard;
using Lucene.QueryParsers.Flexible.Standard.Processors;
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

namespace Lucene.QueryParsers.Flexible.Precedence;

public class PrecedenceQueryParser : StandardQueryParser
{
    /// <summary>
    /// </summary>
    /// <remarks>@seeStandardQueryParser#StandardQueryParser()</remarks>
    public PrecedenceQueryParser()
    {
        SetQueryNodeProcessor(new PrecedenceQueryNodeProcessorPipeline(GetQueryConfigHandler()));
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeStandardQueryParser#StandardQueryParser(Analyzer)</remarks>
    public PrecedenceQueryParser(Analyzer analyzer) : base(analyzer)
    {
        SetQueryNodeProcessor(new PrecedenceQueryNodeProcessorPipeline(GetQueryConfigHandler()));
    }
}
