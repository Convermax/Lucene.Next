namespace Lucene.Index;

/// <summary>
/// An interface for implementations that support 2-phase commit. You can use <see cref="TwoPhaseCommitTool"/> to execute a 2-phase commit algorithm over several <see cref="ITwoPhaseCommit"/>s.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface ITwoPhaseCommit
{
    /// <summary>
    /// The first stage of a 2-phase commit. Implementations should do as much work as possible in this
    /// method, but avoid actual committing changes. If the 2-phase commit fails, <c>Rollback()</c>
    /// is called to discard all changes since last successful commit.
    /// </summary>
    long PrepareCommit();
    /// <summary>
    /// The second phase of a 2-phase commit. Implementations should ideally do very little work in
    /// this method (following <c>PrepareCommit()</c>, and after it returns, the caller can assume
    /// that the changes were successfully committed to the underlying storage.
    /// </summary>
    long Commit();
    /// <summary>
    /// Discards any changes that have occurred since the last commit. In a 2-phase commit algorithm,
    /// where one of the objects failed to <c>Commit()</c> or <c>PrepareCommit()</c>, this method
    /// is used to roll all other objects back to their previous state.
    /// </summary>
    void Rollback();
}
