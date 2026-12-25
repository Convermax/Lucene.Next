using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Standard.Processors;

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
        for (int i = 0; i < Count; i++)
        {
            if (this[i].GetType().Equals(typeof(BooleanQuery2ModifierNodeProcessor)))
            {
                RemoveAt(i--);
            }
        }

        Add(new BooleanModifiersQueryNodeProcessor());
    }
}
