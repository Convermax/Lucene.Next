using System.Text;

namespace Lucene.Util;

/// <summary>
/// Word2Vec unit composed by a term with the associated vector
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public record TermAndVector(BytesRef Term, float[] Vector)
{
    public virtual int Count => Vector.Length;

    /// <summary>
    /// Return a <see cref="Lucene.Util.TermAndVector"/> whose vector is normalized according to the L2 norm.
    /// </summary>
    public virtual TermAndVector NormalizeVector()
    {
        float[] vector = (float[])this.Vector.Clone();
        VectorUtil.L2normalize(vector);
        return new TermAndVector(Term, vector);
    }

    public override string ToString()
    {
        StringBuilder builder = new StringBuilder(this.Term.Utf8ToString());
        builder.Append(" [");
        if (Vector.Length > 0)
        {
            for (int i = 0; i < Vector.Length - 1; i++)
            {
                builder.Append(String.Format(Locale.Root, "{0:F3},", Vector[i]));
            }

            builder.Append(String.Format(Locale.Root, "{0:F3}]", Vector[Vector.Length - 1]));
        }

        return builder.ToString();
    }
}
