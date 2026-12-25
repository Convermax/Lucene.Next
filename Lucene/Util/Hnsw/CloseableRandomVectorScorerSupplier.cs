namespace Lucene.Util.Hnsw;

/// <summary>
/// <para>
/// A supplier that creates <see cref="IUpdateableRandomVectorScorer"/> from an ordinal. Caller should be
/// sure to close after use
/// </para>
/// <para>
/// NOTE: the <c>Copy()</c> returned <see cref="IRandomVectorScorerSupplier"/> is not necessarily
/// closeable
/// </para>
/// </summary>
public interface ICloseableRandomVectorScorerSupplier : IDisposable, IRandomVectorScorerSupplier
{
    int TotalVectorCount();
    static ICloseableRandomVectorScorerSupplier Create(IRandomVectorScorerSupplier supplier, int totalVectorCount, IDisposable onClose)
    {
        return new AnonymousCloseableRandomVectorScorerSupplier(supplier, totalVectorCount, onClose);
    }

    class AnonymousCloseableRandomVectorScorerSupplier : ICloseableRandomVectorScorerSupplier
    {
        private IRandomVectorScorerSupplier supplier;
        private int totalVectorCount;
        private IDisposable onClose;

        public AnonymousCloseableRandomVectorScorerSupplier(IRandomVectorScorerSupplier supplier, int totalVectorCount, IDisposable onClose)
        {
            this.supplier = supplier;
            this.totalVectorCount = totalVectorCount;
            this.onClose = onClose;
        }

        public int TotalVectorCount()
        {
            return totalVectorCount;
        }

        public void Dispose()
        {
            onClose.Dispose();
        }

        public IUpdateableRandomVectorScorer Scorer()
        {
            return supplier.Scorer();
        }

        public IRandomVectorScorerSupplier Copy()
        {
            return supplier.Copy();
        }
    };
}
