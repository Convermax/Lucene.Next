using System.Globalization;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Messages;
using StringUtils = Lucene.QueryParsers.Flexible.Core.Util.StringUtils;

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

public abstract class QueryNodeImpl : IQueryNode, ICloneable
{
    public static readonly string PlaintextFieldName = "_plain";
    private bool isLeaf = true;
    private Dictionary<string, object> tags = new();
    private List<IQueryNode> clauses = null;
    private IQueryNode parent = null;
    protected internal bool toQueryStringIgnoreFields = false;

    protected virtual void Allocate()
    {
        if (this.clauses == null)
        {
            this.clauses = new List<IQueryNode>();
        }
        else
        {
            this.clauses.Clear();
        }
    }

    public void Add(IQueryNode child)
    {
        if (IsLeaf || this.clauses == null || child == null)
        {
            throw new ArgumentException(NLS.GetLocalizedMessage(QueryParserMessages.NodeActionNotSupported, CultureInfo.CurrentCulture));
        }

        this.clauses.Add(child);
        ((QueryNodeImpl)child).SetParent(this);
    }

    public void Add(IList<IQueryNode> children)
    {
        if (IsLeaf || this.clauses == null)
        {
            throw new ArgumentException(NLS.GetLocalizedMessage(QueryParserMessages.NodeActionNotSupported, CultureInfo.CurrentCulture));
        }

        foreach (IQueryNode child in children)
        {
            Add(child);
        }
    }

    public virtual bool IsLeaf
    {
        get => this.isLeaf;
        protected set => this.isLeaf = value;
    }

    public void Set(IList<IQueryNode> children)
    {
        if (IsLeaf || this.clauses == null)
        {
            throw new ArgumentException(NLS.GetLocalizedMessage(QueryParserMessages.NodeActionNotSupported, CultureInfo.CurrentCulture));
        }

        foreach (IQueryNode child in children)
        {
            child.RemoveFromParent();
        }

        List<IQueryNode> existingChildren = new(GetChildren());
        foreach (IQueryNode existingChild in existingChildren)
        {
            existingChild.RemoveFromParent();
        }

        Allocate();
        Add(children);
    }

    public virtual IQueryNode CloneTree()
    {
        QueryNodeImpl clone = (QueryNodeImpl)MemberwiseClone();
        clone.isLeaf = this.isLeaf;
        clone.tags = new Dictionary<string, object>();

        if (this.clauses != null)
        {
            List<IQueryNode> localClauses = new();
            foreach (IQueryNode clause in this.clauses)
            {
                localClauses.Add(clause.CloneTree());
            }

            clone.clauses = localClauses;
        }

        return clone;
    }

    public virtual IQueryNode Clone()
    {
        return CloneTree();
    }

    public IList<IQueryNode> GetChildren()
    {
        if (IsLeaf || this.clauses == null)
        {
            return null;
        }

        return new List<IQueryNode>(this.clauses);
    }

    public virtual void SetTag(string tagName, object value)
    {
        this.tags[tagName.ToLowerInvariant()] = value;
    }

    public virtual void UnsetTag(string tagName)
    {
        this.tags.Remove(tagName.ToLowerInvariant());
    }

    public virtual bool ContainsTag(string tagName)
    {
        return this.tags.ContainsKey(tagName.ToLowerInvariant());
    }

    public virtual object GetTag(string tagName)
    {
        return this.tags.TryGetValue(tagName.ToLowerInvariant(), out object value) ? value : null;
    }

    private void SetParent(IQueryNode parent)
    {
        if (this.parent != parent)
        {
            this.RemoveFromParent();
            this.parent = parent;
        }
    }

    public virtual IQueryNode Parent => this.parent;

    protected virtual bool IsRoot => Parent == null;

    protected virtual bool IsDefaultField(ICharSequence fld)
    {
        if (this.toQueryStringIgnoreFields)
            return true;
        if (fld == null)
            return true;
        if (PlaintextFieldName.Equals(StringUtils.ToString(fld)))
            return true;
        return false;
    }

    public override string ToString()
    {
        return base.ToString();
    }

    public virtual IDictionary<string, object> TagMap => new Dictionary<string, object>(this.tags);

    public virtual void RemoveChildren(IQueryNode childNode)
    {
        if (this.clauses != null)
        {
            for (int i = this.clauses.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(this.clauses[i], childNode))
                {
                    this.clauses.RemoveAt(i);
                }
            }
        }

        childNode.RemoveFromParent();
    }

    public virtual void RemoveFromParent()
    {
        if (this.parent != null)
        {
            IQueryNode oldParent = this.parent;
            this.parent = null;
            oldParent.RemoveChildren(this);
        }
    }

    public abstract ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser);

    object ICloneable.Clone()
    {
        return Clone();
    }
}
