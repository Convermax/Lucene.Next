using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Util;

namespace Lucene.Tests.Store;

public abstract class BaseDirectoryWrapper : FilterDirectory
{
    private bool checkIndexOnClose = true;
    private int levelForCheckOnClose = CheckIndex.Level.MIN_LEVEL_FOR_SLOW_CHECKS;
    protected volatile bool isOpen = true;
    protected BaseDirectoryWrapper(Lucene.Store.Directory @delegate) : base(@delegate)
    {
    }

    public override void Dispose()
    {
        if (isOpen)
        {
            isOpen = false;
            if (checkIndexOnClose && DirectoryReader.IndexExists(this))
            {
                TestUtil.CheckIndex(this, levelForCheckOnClose);
            }
        }

        base.Dispose();
    }

    public virtual bool IsOpen()
    {
        return isOpen;
    }

    /// <summary>
    /// Set whether or not checkindex should be run on close
    /// </summary>
    public virtual void SetCheckIndexOnClose(bool value)
    {
        this.checkIndexOnClose = value;
    }

    public virtual bool GetCheckIndexOnClose()
    {
        return checkIndexOnClose;
    }

    public virtual void SetCrossCheckTermVectorsOnClose(bool value)
    {
        // If true, we are enabling slow checks.
        if (value == true)
        {
            this.levelForCheckOnClose = CheckIndex.Level.MIN_LEVEL_FOR_SLOW_CHECKS;
        }
        else
        {
            this.levelForCheckOnClose = CheckIndex.Level.MIN_LEVEL_FOR_INTEGRITY_CHECKS;
        }
    }

    public virtual int GetLevelForCheckOnClose()
    {
        return levelForCheckOnClose;
    }
}
