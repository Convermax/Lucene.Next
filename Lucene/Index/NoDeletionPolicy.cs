namespace Lucene.Index;

public sealed class NoDeletionPolicy : IndexDeletionPolicy
{
    /// <summary>
    /// The single instance of this class.
    /// </summary>
    public static readonly IndexDeletionPolicy INSTANCE = new NoDeletionPolicy();
    private NoDeletionPolicy()
    {
    }

    public override void OnCommit(IReadOnlyList<IndexCommit> commits)
    {
    }

    public override void OnInit(IReadOnlyList<IndexCommit> commits)
    {
    }
}
