using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Search.Similarities;
public abstract class Normalization
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public Normalization()
    {
    }

    /// <summary>
    /// Returns the normalized term frequency.
    /// </summary>
    /// <param name = "len">the field length.</param>
    public abstract double Tfn(BasicStats stats, double tf, double len);
    /// <summary>
    /// Returns an explanation for the normalized term frequency.
    /// 
    /// <p>The default normalization methods use the field length of the document and the average field
    /// length to compute the normalized term frequency. This method provides a generic explanation for
    /// such methods. Subclasses that use other statistics must override this method.
    /// </summary>
    public virtual Explanation Explain(BasicStats stats, double tf, double len)
    {
        return Explanation.Match((float)(Tfn(stats, tf, len)), GetType().GetSimpleName() + ", computed from:", Explanation.Match((float)(tf), "tf, number of occurrences of term in the document"), Explanation.Match((float)(stats.GetAvgFieldLength()), "avgfl, average length of field across all documents"), Explanation.Match((float)(len), "fl, field length of the document"));
    }

    /// <summary>
    /// Implementation used when there is no normalization.
    /// </summary>
    public sealed class NoNormalization : Normalization
    {
        /// <summary>
        /// Sole constructor: parameter-free
        /// </summary>
        public NoNormalization()
        {
        }

        public override double Tfn(BasicStats stats, double tf, double len)
        {
            return tf;
        }

        public override Explanation Explain(BasicStats stats, double tf, double len)
        {
            return Explanation.Match(1, "no normalization");
        }

        public override string ToString()
        {
            return "";
        }
    }

    /// <summary>
    /// Subclasses must override this method to return the code of the normalization formula. Refer to
    /// the original paper for the list.
    /// </summary>
    public abstract override string ToString();
}