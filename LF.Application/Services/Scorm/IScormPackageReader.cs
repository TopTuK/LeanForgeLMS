using LF.Application.ModelDto.Scorm;

namespace LF.Application.Services.Scorm;

public interface IScormPackageReader
{
    ScormCourseOutline Read(Stream package);
}
