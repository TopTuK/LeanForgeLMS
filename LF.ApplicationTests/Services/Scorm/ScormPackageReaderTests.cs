using System.IO.Compression;
using System.Text;
using LF.Application.Common.Exceptions;
using LF.Application.Services.Scorm;

namespace LF.ApplicationTests.Services.Scorm;

public class ScormPackageReaderTests
{
    private readonly ScormPackageReader _reader = new();

    [Fact]
    public void Read_NestedScorm12_FlattensLeavesAndExtractsBody()
    {
        var manifest = """
            <?xml version="1.0"?>
            <manifest identifier="M1" xmlns="http://www.imsproject.org/xsd/imscp_rootv1p1p2">
              <organizations default="ORG1">
                <organization identifier="ORG1">
                  <title>Safety Course</title>
                  <item identifier="CH1" identifierref="RES_INTRO">
                    <title>Getting started</title>
                    <item identifier="L1" identifierref="RES_L1">
                      <title>Welcome</title>
                    </item>
                    <item identifier="FOLDER">
                      <title>Folder</title>
                      <item identifier="L2" identifierref="RES_L2">
                        <title>Deep lesson</title>
                      </item>
                    </item>
                  </item>
                  <item identifier="LEAF" identifierref="RES_TXT">
                    <title>Notes</title>
                  </item>
                </organization>
              </organizations>
              <resources>
                <resource identifier="RES_INTRO" href="intro.html" />
                <resource identifier="RES_L1" href="welcome.html" />
                <resource identifier="RES_L2" href="sub/deep.html" />
                <resource identifier="RES_TXT" href="notes.txt" />
              </resources>
            </manifest>
            """;

        using var package = Zip(
            ("imsmanifest.xml", manifest),
            ("intro.html", "<html><body><p>Intro</p></body></html>"),
            ("welcome.html", "<html><head><script>bad()</script></head><body><p>Hello</p></body></html>"),
            ("sub/deep.html", "<p>Deep</p>"),
            ("notes.txt", "plain"));

        var outline = _reader.Read(package);

        Assert.Equal("Safety Course", outline.OrganizationTitle);
        Assert.Equal(2, outline.Chapters.Count);

        var chapter = outline.Chapters[0];
        Assert.Equal("Getting started", chapter.Title);
        Assert.Equal(["Getting started", "Welcome", "Deep lesson"], chapter.Lessons.Select(l => l.Title).ToArray());
        Assert.Equal("<p>Intro</p>", chapter.Lessons[0].Html);
        Assert.Equal("<p>Hello</p>", chapter.Lessons[1].Html);
        Assert.Equal("<p>Deep</p>", chapter.Lessons[2].Html);

        var notes = Assert.Single(outline.Chapters[1].Lessons);
        Assert.Equal("Notes", notes.Title);
        Assert.Null(notes.Html);
    }

    [Fact]
    public void Read_FlatManifest_CreatesOneChapterPerLesson()
    {
        var manifest = """
            <?xml version="1.0"?>
            <manifest identifier="M1" xmlns="http://www.imsproject.org/xsd/imscp_rootv1p1p2">
              <organizations default="O">
                <organization identifier="O">
                  <title>Flat</title>
                  <item identifier="A" identifierref="R1"><title>One</title></item>
                  <item identifier="B" identifierref="R2"><title>Two</title></item>
                  <item identifier="C" identifierref="R3"><title>Missing</title></item>
                </organization>
              </organizations>
              <resources>
                <resource identifier="R1" href="one.html" />
                <resource identifier="R2" href="two.html?x=1#y" />
                <resource identifier="R3" href="absent.html" />
              </resources>
            </manifest>
            """;

        using var package = Zip(
            ("imsmanifest.xml", manifest),
            ("one.html", "<body>Hi</body>"),
            ("two.html", "<body>There</body>"));

        var outline = _reader.Read(package);

        Assert.Equal(["One", "Two", "Missing"], outline.Chapters.Select(c => c.Title).ToArray());
        Assert.Equal("Hi", Assert.Single(outline.Chapters[0].Lessons).Html);
        Assert.Equal("There", Assert.Single(outline.Chapters[1].Lessons).Html);
        Assert.Null(Assert.Single(outline.Chapters[2].Lessons).Html);
    }

    [Fact]
    public void Read_Scorm2004_UsesDefaultOrganizationLomAndXmlBase()
    {
        var manifest = """
            <?xml version="1.0"?>
            <manifest identifier="M" xmlns="http://www.imsglobal.org/xsd/imscp_v1p1">
              <metadata>
                <lom xmlns="http://ltsc.ieee.org/xsd/LOM">
                  <general>
                    <title><string>LOM Title</string></title>
                    <description><string>Course about safety</string></description>
                  </general>
                </lom>
              </metadata>
              <organizations default="SECOND">
                <organization identifier="FIRST">
                  <title>Ignored</title>
                  <item identifier="X" identifierref="RX"><title>Skip me</title></item>
                </organization>
                <organization identifier="SECOND">
                  <title>Chosen</title>
                  <item identifier="Y" identifierref="RY"><title>Kept</title></item>
                </organization>
              </organizations>
              <resources xml:base="content/">
                <resource identifier="RX" href="skip.html" />
                <resource identifier="RY" href="kept.html" />
              </resources>
            </manifest>
            """;

        using var package = Zip(
            ("imsmanifest.xml", manifest),
            ("content/kept.html", "<html><body><p>Kept body</p></body></html>"),
            ("content/skip.html", "<body>nope</body>"));

        var outline = _reader.Read(package);

        Assert.Equal("Chosen", outline.OrganizationTitle);
        Assert.Equal("LOM Title", outline.LomTitle);
        Assert.Equal("Course about safety", outline.LomDescription);
        var lesson = Assert.Single(Assert.Single(outline.Chapters).Lessons);
        Assert.Equal("Kept", lesson.Title);
        Assert.Equal("<p>Kept body</p>", lesson.Html);
    }

    [Fact]
    public void Read_ManifestInSingleFolder_ResolvesHtmlBesideIt()
    {
        var manifest = """
            <?xml version="1.0"?>
            <manifest identifier="M1" xmlns="http://www.imsproject.org/xsd/imscp_rootv1p1p2">
              <organizations default="O">
                <organization identifier="O">
                  <title>Wrapped</title>
                  <item identifier="A" identifierref="R1"><title>Page</title></item>
                </organization>
              </organizations>
              <resources>
                <resource identifier="R1" href="lesson.html" />
              </resources>
            </manifest>
            """;

        using var package = Zip(
            ("pkg/imsmanifest.xml", manifest),
            ("pkg/lesson.html", "<body><p>Inside</p></body>"));

        var lesson = Assert.Single(Assert.Single(_reader.Read(package).Chapters).Lessons);
        Assert.Equal("<p>Inside</p>", lesson.Html);
    }

    [Fact]
    public void Read_MissingManifest_Throws()
    {
        using var package = Zip(("readme.txt", "hello"));

        var ex = Assert.Throws<InvalidScormPackageException>(() => _reader.Read(package));
        Assert.Contains("imsmanifest.xml", ex.Message);
    }

    [Fact]
    public void Read_OrganizationWithoutItems_Throws()
    {
        var manifest = """
            <?xml version="1.0"?>
            <manifest identifier="M1" xmlns="http://www.imsproject.org/xsd/imscp_rootv1p1p2">
              <organizations default="O">
                <organization identifier="O"><title>Empty</title></organization>
              </organizations>
              <resources />
            </manifest>
            """;

        using var package = Zip(("imsmanifest.xml", manifest));

        var ex = Assert.Throws<InvalidScormPackageException>(() => _reader.Read(package));
        Assert.Contains("lessons", ex.Message);
    }

    [Fact]
    public void Read_HrefThatEscapesPackage_Throws()
    {
        var manifest = """
            <?xml version="1.0"?>
            <manifest identifier="M1" xmlns="http://www.imsproject.org/xsd/imscp_rootv1p1p2">
              <organizations default="O">
                <organization identifier="O">
                  <title>Bad</title>
                  <item identifier="A" identifierref="R1"><title>Escape</title></item>
                </organization>
              </organizations>
              <resources>
                <resource identifier="R1" href="../secret.html" />
              </resources>
            </manifest>
            """;

        using var package = Zip(("imsmanifest.xml", manifest), ("secret.html", "<body>no</body>"));

        var ex = Assert.Throws<InvalidScormPackageException>(() => _reader.Read(package));
        Assert.Contains("escapes", ex.Message);
    }

    [Fact]
    public void Read_EntryNameThatEscapesPackage_Throws()
    {
        using var package = Zip(("../secret.html", "no"));

        var ex = Assert.Throws<InvalidScormPackageException>(() => _reader.Read(package));
        Assert.Contains("unsafe path", ex.Message);
    }

    [Fact]
    public void Read_TooManyEntries_Throws()
    {
        using var package = Zip(Enumerable.Range(0, ScormPackageLimits.MaxEntries + 1).Select(i => ($"f{i}.txt", "x")).ToArray());

        var ex = Assert.Throws<InvalidScormPackageException>(() => _reader.Read(package));
        Assert.Contains("too many files", ex.Message);
    }

    private static MemoryStream Zip(params (string Name, string Content)[] files)
    {
        var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in files)
            {
                var entry = archive.CreateEntry(name);
                using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                writer.Write(content);
            }
        }

        stream.Position = 0;
        return stream;
    }
}
