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

/// <summary>
/// <para>
/// This query parser works exactly as the standard query parser ( <see cref="StandardQueryParser"/> ),
/// except that it respect the boolean precedence, so &lt;a AND b OR c AND d&gt; is parsed to &lt;(+a
/// +b) (+c +d)&gt; instead of &lt;+a +b +c +d&gt;.
/// </para>
/// <para>
/// EXPERT: This class extends <see cref="StandardQueryParser"/>, but uses <see cref="PrecedenceQueryNodeProcessorPipeline"/> instead of <see cref="StandardQueryNodeProcessorPipeline"/> to
/// process the query tree.
/// </para>
/// </summary>
/// <seealso cref="StandardQueryParser"/>
public class PrecedenceQueryParser : StandardQueryParser
{
    /// <seealso cref="Lucene.QueryParsers.Flexible.Standard.StandardQueryParser.StandardQueryParser()"/>
    public PrecedenceQueryParser()
    {
        SetQueryNodeProcessor(new PrecedenceQueryNodeProcessorPipeline(GetQueryConfigHandler()));
    }

    /// <seealso cref="Lucene.QueryParsers.Flexible.Standard.StandardQueryParser.StandardQueryParser(Analyzer)"/>
    public PrecedenceQueryParser(Analyzer analyzer) : base(analyzer)
    {
        SetQueryNodeProcessor(new PrecedenceQueryNodeProcessorPipeline(GetQueryConfigHandler()));
    }
}
