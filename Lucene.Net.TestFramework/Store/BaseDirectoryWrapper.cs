using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Tests.Store;
public abstract class BaseDirectoryWrapper : FilterDirectory
{
    private bool checkIndexOnClose = true;
    private int levelForCheckOnClose = CheckIndex.Level.MIN_LEVEL_FOR_SLOW_CHECKS;
    protected volatile bool isOpen = true;
    protected BaseDirectoryWrapper(Org.Apache.Lucene.Store.Directory @delegate) : base(@delegate)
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