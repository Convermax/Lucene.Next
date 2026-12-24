using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Standard.Config;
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

namespace Lucene.Queryparser.Flexible.Standard.Nodes;

public class PointRangeQueryNode : AbstractRangeQueryNode<PointQueryNode>
{
    public PointsConfig numericConfig;
    /// <summary>
    /// Constructs a {@link PointRangeQueryNode} object using the given {@link PointQueryNode} as its
    /// bounds and {@link PointsConfig}.
    /// </summary>
    /// <param name = "lower">the lower bound</param>
    /// <param name = "upper">the upper bound</param>
    /// <param name = "lowerInclusive"><code>true</code> if the lower bound is inclusive, otherwise, <code>false
    ///     </code></param>
    /// <param name = "upperInclusive"><code>true</code> if the upper bound is inclusive, otherwise, <code>false
    ///     </code></param>
    /// <param name = "numericConfig">the {@link PointsConfig} that represents associated with the upper and
    ///     lower bounds</param>
    /// <remarks>@see#setBounds(PointQueryNode, PointQueryNode, boolean, boolean, PointsConfig)</remarks>
    public PointRangeQueryNode(PointQueryNode lower, PointQueryNode upper, bool lowerInclusive, bool upperInclusive, PointsConfig numericConfig)
    {
        SetBounds(lower, upper, lowerInclusive, upperInclusive, numericConfig);
    }

    /// <summary>
    /// Sets the upper and lower bounds of this range query node and the {@link PointsConfig}
    /// associated with these bounds.
    /// </summary>
    /// <param name = "lower">the lower bound</param>
    /// <param name = "upper">the upper bound</param>
    /// <param name = "lowerInclusive"><code>true</code> if the lower bound is inclusive, otherwise, <code>false
    ///     </code></param>
    /// <param name = "upperInclusive"><code>true</code> if the upper bound is inclusive, otherwise, <code>false
    ///     </code></param>
    /// <param name = "pointsConfig">the {@link PointsConfig} that represents associated with the upper and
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
    /// Returns the {@link PointsConfig} associated with the lower and upper bounds.
    /// </summary>
    /// <returns>the {@link PointsConfig} associated with the lower and upper bounds</returns>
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
