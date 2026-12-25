using Lucene.QueryParsers.Flexible.Core.Parser;
using static Lucene.QueryParsers.Flexible.Core.Parser.IEscapeQuerySyntax;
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

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// <para>
/// A <see cref="PathQueryNode"/> is used to store queries like /company/USA/California
/// /product/shoes/brown. QueryText are objects that contain the text, begin position and end
/// position in the query.
/// </para>
/// <para>
/// Example how the text parser creates these objects:
/// </para>
/// <code>
/// List values = ArrayList();
/// values.add(new PathQueryNode.QueryText("company", 1, 7));
/// values.add(new PathQueryNode.QueryText("USA", 9, 12));
/// values.add(new PathQueryNode.QueryText("California", 14, 23));
/// QueryNode q = new PathQueryNode(values);
/// </code>
/// </summary>
public class PathQueryNode : QueryNodeImpl
{
    /// <summary>
    /// Term text with a beginning and end position
    /// </summary>
    public class QueryText : ICloneable
    {
        internal ICharSequence value;
        /// <summary>
        /// != null The term's begin position.
        /// </summary>
        internal int begin;
        /// <summary>
        /// The term's end position.
        /// </summary>
        internal int end;
        /// <summary>
        /// </summary>
        /// <param name = "value">- text value</param>
        /// <param name = "begin">- position in the query string</param>
        /// <param name = "end">- position in the query string</param>
        public QueryText(ICharSequence value, int begin, int end) : base()
        {
            this.value = value;
            this.begin = begin;
            this.end = end;
        }

        public virtual QueryText Clone()
        {
            QueryText clone = (QueryText)(base.Clone());
            clone.value = this.value;
            clone.begin = this.begin;
            clone.end = this.end;
            return clone;
        }

        /// <summary>
        /// </summary>
        /// <returns>the value</returns>
        public virtual ICharSequence GetValue()
        {
            return value;
        }

        /// <summary>
        /// </summary>
        /// <returns>the begin</returns>
        public virtual int GetBegin()
        {
            return begin;
        }

        /// <summary>
        /// </summary>
        /// <returns>the end</returns>
        public virtual int GetEnd()
        {
            return end;
        }

        public override string ToString()
        {
            return value + ", " + begin + ", " + end;
        }

        object System.ICloneable.Clone()
        {
            return Clone();
        }
    }

    private IList<QueryText> values;
    /// <summary>
    /// </summary>
    /// <param name = "pathElements">- List of QueryText objects</param>
    public PathQueryNode(IList<QueryText> pathElements)
    {
        this.values = pathElements;
        if (pathElements.Count <= 1)
        {
            // this should not happen
            throw new Exception("PathQuerynode requires more 2 or more path elements.");
        }
    }

    /// <summary>
    /// Returns the a List with all QueryText elements
    /// </summary>
    /// <returns>QueryText List size</returns>
    public virtual IList<QueryText> GetPathElements()
    {
        return values;
    }

    /// <summary>
    /// Returns the a List with all QueryText elements
    /// </summary>
    public virtual void SetPathElements(IList<QueryText> elements)
    {
        this.values = elements;
    }

    /// <summary>
    /// Returns the a specific QueryText element
    /// </summary>
    /// <returns>QueryText List size</returns>
    public virtual QueryText GetPathElement(int index)
    {
        return values[index];
    }

    /// <summary>
    /// Returns the ICharSequence value of a specific QueryText element
    /// </summary>
    /// <returns>the ICharSequence for a specific QueryText element</returns>
    public virtual ICharSequence GetFirstPathElement()
    {
        return values[0].value;
    }

    /// <summary>
    /// Returns a List QueryText element from position startIndex
    /// </summary>
    /// <returns>a List QueryText element from position startIndex</returns>
    public virtual IList<QueryText> GetPathElements(int startIndex)
    {
        IList<PathQueryNode.QueryText> rValues = new List();
        for (int i = startIndex; i < this.values.Count; i++)
        {
            try
            {
                rValues.Add(this.values[i].Clone());
            }
            catch (CloneNotSupportedException e)
            {
            }
        }

        return rValues;
    }

    private ICharSequence GetPathString()
    {
        StringBuilder path = new StringBuilder();
        foreach (QueryText pathelement in values)
        {
            path.Append("/").Append(pathelement.value);
        }

        return path.ToString();
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escaper)
    {
        StringBuilder path = new StringBuilder();
        path.Append("/").Append(GetFirstPathElement());
        foreach (QueryText pathelement in GetPathElements(1))
        {
            ICharSequence value = escaper.Escape(pathelement.value, Locale.GetDefault(), Type.STRING);
            path.Append("/\"").Append(value).Append("\"");
        }

        return path.ToString();
    }

    public override string ToString()
    {
        QueryText text = this.values[0];
        return "<path start='" + text.begin + "' end='" + text.end + "' path='" + GetPathString() + "'/>";
    }

    public override IQueryNode CloneTree()
    {
        PathQueryNode clone = (PathQueryNode)(base.CloneTree());
        // copy children
        if (this.values != null)
        {
            IList<QueryText> localValues = new List();
            foreach (QueryText value in this.values)
            {
                localValues.Add(value.Clone());
            }

            clone.values = localValues;
        }

        return clone;
    }
}
