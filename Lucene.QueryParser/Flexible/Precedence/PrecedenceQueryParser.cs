using Lucene.Analysis;
using Lucene.Queryparser.Flexible.Precedence.Processors;
using Lucene.Queryparser.Flexible.Standard;
using Lucene.Queryparser.Flexible.Standard.Processors;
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

namespace Lucene.Queryparser.Flexible.Precedence;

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
