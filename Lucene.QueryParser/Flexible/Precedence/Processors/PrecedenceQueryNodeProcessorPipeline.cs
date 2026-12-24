using Lucene.Queryparser.Flexible.Core.Config;
using Lucene.Queryparser.Flexible.Precedence;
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

namespace Lucene.Queryparser.Flexible.Precedence.Processors;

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
