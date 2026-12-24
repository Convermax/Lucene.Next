namespace Lucene.Util.Hnsw;

/// <summary>
/// <para>
/// A supplier that creates <see cref="UpdateableRandomVectorScorer"/> from an ordinal. Caller should be
/// sure to close after use
/// </para>
/// <para>
/// NOTE: the <c>Copy()</c> returned <see cref="RandomVectorScorerSupplier"/> is not necessarily
/// closeable
/// </para>
/// </summary>
public interface CloseableRandomVectorScorerSupplier : IDisposable, RandomVectorScorerSupplier
{
    int TotalVectorCount();
    static CloseableRandomVectorScorerSupplier Create(RandomVectorScorerSupplier supplier, int totalVectorCount, IDisposable onClose)
    {
        return new AnonymousCloseableRandomVectorScorerSupplier(supplier, totalVectorCount, onClose);
    }

    class AnonymousCloseableRandomVectorScorerSupplier : CloseableRandomVectorScorerSupplier
    {
        private RandomVectorScorerSupplier supplier;
        private int totalVectorCount;
        private IDisposable onClose;

        public AnonymousCloseableRandomVectorScorerSupplier(RandomVectorScorerSupplier supplier, int totalVectorCount, IDisposable onClose)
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

        public UpdateableRandomVectorScorer Scorer()
        {
            return supplier.Scorer();
        }

        public RandomVectorScorerSupplier Copy()
        {
            return supplier.Copy();
        }
    };
}
