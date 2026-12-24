using System.Diagnostics;

namespace Lucene.Support;

public class ProcessBuilder
{
    public ProcessBuilder(IList<string> args)
    {
    }

    public ProcessBuilder Directory(FileInfo fileInfo)
    {
        throw new NotImplementedException();
    }

    public ProcessBuilder InheritIO()
    {
        throw new NotImplementedException();
    }

    public ProcessBuilder RedirectError(FileInfo fileInfo)
    {
        throw new NotImplementedException();
    }

    public ProcessBuilder RedirectErrorStream(bool v)
    {
        throw new NotImplementedException();
    }

    public ProcessBuilder RedirectInput(object iNHERIT)
    {
        throw new NotImplementedException();
    }

    public ProcessBuilder RedirectOutput(FileInfo fileInfo)
    {
        throw new NotImplementedException();
    }

    public Process Start()
    {
        throw new NotImplementedException();
    }
}
