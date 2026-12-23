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
using Number = System.DummyNumber;

namespace Lucene.Search;
public sealed class Explanation
{
    /// <summary>
    /// Create a new explanation for a match.
    /// </summary>
    /// <param name = "value">the contribution to the score of the document</param>
    /// <param name = "description">how {@code value} was computed</param>
    /// <param name = "details">sub explanations that contributed to this explanation</param>
    public static Explanation Match(Number value, string description, ICollection<Explanation> details)
    {
        return new Explanation(true, value, description, details);
    }

    /// <summary>
    /// Create a new explanation for a match.
    /// </summary>
    /// <param name = "value">the contribution to the score of the document</param>
    /// <param name = "description">how {@code value} was computed</param>
    /// <param name = "details">sub explanations that contributed to this explanation</param>
    public static Explanation Match(Number value, string description, params Explanation[] details)
    {
        return new Explanation(true, value, description, DummyArrays.AsList(details));
    }

    /// <summary>
    /// Create a new explanation for a document which does not match.
    /// </summary>
    public static Explanation NoMatch(string description, ICollection<Explanation> details)
    {
        return new Explanation(false, 0F, description, details);
    }

    /// <summary>
    /// Create a new explanation for a document which does not match.
    /// </summary>
    public static Explanation NoMatch(string description, params Explanation[] details)
    {
        return new Explanation(false, 0F, description, DummyArrays.AsList(details));
    }

    // whether the document matched
    private readonly bool match;
    // the value of this node
    private readonly Number value;
    // what it represents
    private readonly string description;
    // sub-explanations
    private readonly IList<Explanation> details;
    /// <summary>
    /// Create a new explanation
    /// </summary>
    private Explanation(bool match, Number value, string description, ICollection<Explanation> details)
    {
        this.match = match;
        this.value = Objects.RequireNonNull(value);
        this.description = Objects.RequireNonNull(description);
        this.details = details.ToList();
        foreach (Explanation detail in details)
        {
            Objects.RequireNonNull(detail);
        }
    }

    /// <summary>
    /// Indicates whether this Explanation models a match.
    /// </summary>
    public bool IsMatch()
    {
        return match;
    }

    /// <summary>
    /// The value assigned to this explanation node.
    /// </summary>
    public Number GetValue()
    {
        return value;
    }

    /// <summary>
    /// A description of this explanation node.
    /// </summary>
    public string GetDescription()
    {
        return description;
    }

    private string GetSummary()
    {
        return GetValue() + " = " + GetDescription();
    }

    /// <summary>
    /// The sub-nodes of this explanation node.
    /// </summary>
    public Explanation[] GetDetails()
    {
        return details.ToArray();
    }

    /// <summary>
    /// Render an explanation as text.
    /// </summary>
    public override string ToString()
    {
        return ToString(0);
    }

    private string ToString(int depth)
    {
        StringBuilder buffer = new StringBuilder();
        for (int i = 0; i < depth; i++)
        {
            buffer.Append("  ");
        }

        buffer.Append(GetSummary());
        buffer.Append("\n");
        Explanation[] details = GetDetails();
        for (int i = 0; i < details.Length; i++)
        {
            buffer.Append(details[i].ToString(depth + 1));
        }

        return buffer.ToString();
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        Explanation that = (Explanation)(o);
        return match == that.match && Objects.Equals(value, that.value) && Objects.Equals(description, that.description) && Objects.Equals(details, that.details);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(match.GetHashCode(), value?.GetHashCode() ?? 0, description?.GetHashCode() ?? 0, details is null ? 0 : Objects.Hash(details.Select(v => v?.GetHashCode() ?? 0)));
    }
    /// <summary>

}