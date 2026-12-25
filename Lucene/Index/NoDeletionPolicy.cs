namespace Lucene.Index;

/// <summary>
/// An <see cref="IndexDeletionPolicy"/> which keeps all index commits around, never deleting them. This
/// class is a singleton and can be accessed by referencing <c>INSTANCE</c>.
/// </summary>
public sealed class NoDeletionPolicy : IndexDeletionPolicy
{
    /// <summary>
    /// The single instance of this class.
    /// </summary>
    public static readonly IndexDeletionPolicy Instance = new NoDeletionPolicy();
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
