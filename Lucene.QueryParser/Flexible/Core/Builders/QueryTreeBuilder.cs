using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Messages;
using Lucene.QueryParsers.Flexible.Standard.Parser;

namespace Lucene.QueryParsers.Flexible.Core.Builders;

public class QueryTreeBuilder : IQueryBuilder
{
    public static readonly string QueryTreeBuilderTagid = typeof(QueryTreeBuilder).FullName;
    private Dictionary<Type, IQueryBuilder> queryNodeBuilders;
    private Dictionary<string, IQueryBuilder> fieldNameBuilders;

    public QueryTreeBuilder()
    {
    }

    public virtual void SetBuilder(ICharSequence fieldName, IQueryBuilder builder)
    {
        this.fieldNameBuilders ??= new Dictionary<string, IQueryBuilder>();
        this.fieldNameBuilders[fieldName.ToString()] = builder;
    }

    public virtual void SetBuilder(Type queryNodeClass, IQueryBuilder builder)
    {
        this.queryNodeBuilders ??= new Dictionary<Type, IQueryBuilder>();
        this.queryNodeBuilders[queryNodeClass] = builder;
    }

    private void Process(IQueryNode node)
    {
        if (node != null)
        {
            IQueryBuilder builder = GetBuilder(node);
            if (builder is not QueryTreeBuilder)
            {
                IList<IQueryNode> children = node.GetChildren();
                if (children != null)
                {
                    foreach (IQueryNode child in children)
                    {
                        Process(child);
                    }
                }
            }

            ProcessNode(node, builder);
        }
    }

    private IQueryBuilder GetBuilder(IQueryNode node)
    {
        IQueryBuilder builder = null;
        if (this.fieldNameBuilders != null && node is IFieldableNode fieldableNode)
        {
            ICharSequence field = fieldableNode.Field;
            string fieldName = field?.ToString();
            if (fieldName != null)
            {
                this.fieldNameBuilders.TryGetValue(fieldName, out builder);
            }
        }

        if (builder == null && this.queryNodeBuilders != null)
        {
            Type clazz = node.GetType();
            do
            {
                builder = GetQueryBuilder(clazz);
                if (builder == null)
                {
                    Type[] classes = clazz.GetInterfaces();
                    foreach (Type actualClass in classes)
                    {
                        builder = GetQueryBuilder(actualClass);
                        if (builder != null)
                        {
                            break;
                        }
                    }
                }
            }
            while (builder == null && (clazz = clazz.BaseType) != null);
        }

        return builder;
    }

    private void ProcessNode(IQueryNode node, IQueryBuilder builder)
    {
        if (builder == null)
        {
            throw new QueryNodeException(new MessageImpl(QueryParserMessages.LuceneQueryConversionError, node.ToQueryString(new EscapeQuerySyntaxImpl()), node.GetType().FullName));
        }

        object obj = builder.Build(node);
        if (obj != null)
        {
            node.SetTag(QueryTreeBuilderTagid, obj);
        }
    }

    private IQueryBuilder GetQueryBuilder(Type clazz)
    {
        if (typeof(IQueryNode).IsAssignableFrom(clazz) && this.queryNodeBuilders.TryGetValue(clazz, out IQueryBuilder builder))
        {
            return builder;
        }

        return null;
    }

    public virtual object Build(IQueryNode queryNode)
    {
        Process(queryNode);
        return queryNode.GetTag(QueryTreeBuilderTagid);
    }
}
