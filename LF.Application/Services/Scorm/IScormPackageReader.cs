using LF.Application.ModelDto.Scorm;

namespace LF.Application.Services.Scorm;

public interface IScormPackageReader
{
    ScormPackageReadResult Read(Stream package);
}
