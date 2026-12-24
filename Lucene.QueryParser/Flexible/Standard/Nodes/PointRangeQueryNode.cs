using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Standard.Config;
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

namespace Lucene.QueryParsers.Flexible.Standard.Nodes;

/// <summary>
/// This query node represents a range query composed by <see cref="PointQueryNode"/> bounds, which means
/// the bound values are <see cref="Number"/>s.
/// </summary>
/// <seealso cref="PointQueryNode"/>
/// <seealso cref="AbstractRangeQueryNode{T}"/>
public class PointRangeQueryNode : AbstractRangeQueryNode<PointQueryNode>
{
    public PointsConfig numericConfig;
    /// <summary>
    /// Constructs a <see cref="PointRangeQueryNode"/> object using the given <see cref="PointQueryNode"/> as its
    /// bounds and <see cref="PointsConfig"/>.
    /// </summary>
    /// <param name="lower">the lower bound</param>
    /// <param name="upper">the upper bound</param>
    /// <param name="lowerInclusive"><c>true</c> if the lower bound is inclusive, otherwise, <c>false</c></param>
    /// <param name="upperInclusive"><c>true</c> if the upper bound is inclusive, otherwise, <c>false</c></param>
    /// <param name="numericConfig">the <see cref="PointsConfig"/> that represents associated with the upper and
    ///     lower bounds</param>
    /// <seealso cref="SetBounds(PointQueryNode, PointQueryNode, bool, bool, PointsConfig)"/>
    public PointRangeQueryNode(PointQueryNode lower, PointQueryNode upper, bool lowerInclusive, bool upperInclusive, PointsConfig numericConfig)
    {
        SetBounds(lower, upper, lowerInclusive, upperInclusive, numericConfig);
    }

    /// <summary>
    /// Sets the upper and lower bounds of this range query node and the <see cref="PointsConfig"/>
    /// associated with these bounds.
    /// </summary>
    /// <param name="lower">the lower bound</param>
    /// <param name="upper">the upper bound</param>
    /// <param name="lowerInclusive"><c>true</c> if the lower bound is inclusive, otherwise, <c>false</c></param>
    /// <param name="upperInclusive"><c>true</c> if the upper bound is inclusive, otherwise, <c>false</c></param>
    /// <param name="pointsConfig">the <see cref="PointsConfig"/> that represents associated with the upper and
    ///     lower bounds</param>
    public virtual void SetBounds(PointQueryNode lower, PointQueryNode upper, bool lowerInclusive, bool upperInclusive, PointsConfig pointsConfig)
    {
        if (pointsConfig == null)
        {
            throw new ArgumentException("pointsConfig must not be null!");
        }

        Type lowerNumberType, upperNumberType;
        if (lower != null && lower.GetValue() != null)
        {
            lowerNumberType = lower.GetValue().GetType();
        }
        else
        {
            lowerNumberType = null;
        }

        if (upper != null && upper.GetValue() != null)
        {
            upperNumberType = upper.GetValue().GetType();
        }
        else
        {
            upperNumberType = null;
        }

        if (lowerNumberType != null && !lowerNumberType.Equals(pointsConfig.GetType()))
        {
            throw new ArgumentException("lower value's type should be the same as numericConfig type: " + lowerNumberType + " != " + pointsConfig.GetType());
        }

        if (upperNumberType != null && !upperNumberType.Equals(pointsConfig.GetType()))
        {
            throw new ArgumentException("upper value's type should be the same as numericConfig type: " + upperNumberType + " != " + pointsConfig.GetType());
        }

        base.SetBounds(lower, upper, lowerInclusive, upperInclusive);
        this.numericConfig = pointsConfig;
    }

    /// <summary>
    /// Returns the <see cref="PointsConfig"/> associated with the lower and upper bounds.
    /// </summary>
    /// <returns>the <see cref="PointsConfig"/> associated with the lower and upper bounds</returns>
    public virtual PointsConfig GetPointsConfig()
    {
        return this.numericConfig;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("<pointRange lowerInclusive='");
        sb.Append(JavaText.Format(IsLowerInclusive()));
        sb.Append("' upperInclusive='");
        sb.Append(JavaText.Format(IsUpperInclusive()));
        sb.Append("' type='");
        sb.Append(numericConfig.GetType().GetSimpleName());
        sb.Append("'>\n");
        sb.Append(GetLowerBound()).Append('\n');
        sb.Append(GetUpperBound()).Append('\n');
        sb.Append("</pointRange>");
        return sb.ToString();
    }
}
