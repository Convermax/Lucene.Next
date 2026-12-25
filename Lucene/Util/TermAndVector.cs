using System.Text;

namespace Lucene.Util;

/// <summary>
/// Word2Vec unit composed by a term with the associated vector
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public record TermAndVector(BytesRef term, float[] vector)
{
    public virtual int Size()
    {
        return vector.Length;
    }

    /// <summary>
    /// Return a <see cref="Lucene.Util.TermAndVector"/> whose vector is normalized according to the L2 norm.
    /// </summary>
    public virtual TermAndVector NormalizeVector()
    {
        float[] vector = (float[])this.vector.Clone();
        VectorUtil.L2normalize(vector);
        return new TermAndVector(term, vector);
    }

    public override string ToString()
    {
        StringBuilder builder = new StringBuilder(this.term.Utf8ToString());
        builder.Append(" [");
        if (vector.Length > 0)
        {
            for (int i = 0; i < vector.Length - 1; i++)
            {
                builder.Append(String.Format(Locale.Root, "{0:F3},", vector[i]));
            }

            builder.Append(String.Format(Locale.Root, "{0:F3}]", vector[vector.Length - 1]));
        }

        return builder.ToString();
    }
}
