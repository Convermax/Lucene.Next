namespace Lucene.Index;

/// <summary>
/// <para>
/// Utility methods for working with a <see cref="IndexReader"/> as if it were a <see cref="LeafReader"/>.
/// </para>
/// <para>
/// <b>NOTE</b>: for composite readers, you'll get better performance by gathering the sub readers
/// using <see cref="IndexReader.GetContext()"/> to get the atomic leaves and then operate per-LeafReader,
/// instead of using this class.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class MultiLeafReader
{
    private MultiLeafReader()
    {
    }
}
