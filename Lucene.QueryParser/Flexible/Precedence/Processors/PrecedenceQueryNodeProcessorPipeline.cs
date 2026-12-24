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

/// <summary>
/// <para>
/// This processor pipeline extends <see cref="StandardQueryNodeProcessorPipeline"/> and enables boolean
/// precedence on it.
/// </para>
/// <para>
/// EXPERT: the precedence is enabled by removing <see cref="BooleanQuery2ModifierNodeProcessor"/> from
/// the <see cref="StandardQueryNodeProcessorPipeline"/> and appending <see cref="BooleanModifiersQueryNodeProcessor"/> to the pipeline.
/// </para>
/// </summary>
/// <seealso cref="PrecedenceQueryParser"/>
/// <seealso cref="StandardQueryNodeProcessorPipeline"/>
public class PrecedenceQueryNodeProcessorPipeline : StandardQueryNodeProcessorPipeline
{
    /// <seealso cref="Lucene.QueryParsers.Flexible.Standard.Processors.StandardQueryNodeProcessorPipeline.StandardQueryNodeProcessorPipeline(QueryConfigHandler)"/>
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
