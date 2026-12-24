using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Precedence;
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

namespace Lucene.QueryParsers.Flexible.Precedence.Processors;

public class PrecedenceQueryNodeProcessorPipeline : StandardQueryNodeProcessorPipeline
{
    /// <summary>
    /// </summary>
    /// <remarks>@seeStandardQueryNodeProcessorPipeline#StandardQueryNodeProcessorPipeline(QueryConfigHandler)</remarks>
    public PrecedenceQueryNodeProcessorPipeline(QueryConfigHandler queryConfig) : base(queryConfig)
    {
        for (int i = 0; i < Size(); i++)
        {
            if (Get(i).GetType().Equals(typeof(BooleanQuery2ModifierNodeProcessor)))
            {
                Remove(i--);
            }
        }

        Add(new BooleanModifiersQueryNodeProcessor());
    }
}
