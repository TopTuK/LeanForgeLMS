using System.IO.Compression;
using System.Text;
using LF.Application.Common.Exceptions;
using LF.Application.ModelDto.Scorm;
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

    [Fact]
    public void Read_NestedItemWithResourceAndChildren_KeepsTheParentLesson()
    {
        var manifest = """
            <?xml version="1.0"?>
            <manifest identifier="M1" xmlns="http://www.adlnet.org/xsd/adlcp_v1p3">
              <organizations default="ORG1">
                <organization identifier="ORG1">
                  <title>Nested</title>
                  <item identifier="CH1">
                    <title>Module</title>
                    <item identifier="PARENT" identifierref="RES_PARENT">
                      <title>Overview</title>
                      <item identifier="L1" identifierref="RES_L1">
                        <title>Details</title>
                      </item>
                    </item>
                  </item>
                </organization>
              </organizations>
              <resources>
                <resource identifier="RES_PARENT" href="overview.html" />
                <resource identifier="RES_L1" href="details.html" />
              </resources>
            </manifest>
            """;

        using var package = Zip(
            ("imsmanifest.xml", manifest),
            ("overview.html", "<body><p>Overview</p></body>"),
            ("details.html", "<body><p>Details</p></body>"));

        var lessons = Assert.Single(_reader.Read(package).Chapters).Lessons;

        Assert.Equal(["Overview", "Details"], lessons.Select(l => l.Title).ToArray());
        Assert.Equal("<p>Overview</p>", lessons[0].Html);
        Assert.Equal("<p>Details</p>", lessons[1].Html);
    }

    [Fact]
    public void Read_ItemBase_DoesNotApplyToTheResourceHref()
    {
        // An item's xml:base scopes the item subtree only; the resource href resolves against the
        // manifest, resources and resource bases.
        var manifest = SingleLessonManifest(
            "identifierref=\"R1\" xml:base=\"navigation/\"",
            "<resource identifier=\"R1\" href=\"lesson.html\" />",
            resourcesAttributes: "xml:base=\"content/\"");

        using var package = Zip(
            ("imsmanifest.xml", manifest),
            ("content/lesson.html", "<body><p>Found</p></body>"));

        var lesson = Assert.Single(Assert.Single(_reader.Read(package).Chapters).Lessons);

        Assert.Equal("<p>Found</p>", lesson.Html);
    }

    [Fact]
    public void Read_BaseThatNamesAFile_ResolvesLikeAUri()
    {
        // XML Base follows RFC 3986: "lesson.html" against "content/base.html" is "content/lesson.html",
        // not "content/base.html/lesson.html".
        var manifest = SingleLessonManifest(
            "identifierref=\"R1\"",
            "<resource identifier=\"R1\" href=\"lesson.html\" />",
            resourcesAttributes: "xml:base=\"content/base.html\"");

        using var package = Zip(
            ("imsmanifest.xml", manifest),
            ("content/lesson.html", "<body><p>Sibling</p></body>"));

        var lesson = Assert.Single(Assert.Single(_reader.Read(package).Chapters).Lessons);

        Assert.Equal("<p>Sibling</p>", lesson.Html);
    }

    [Fact]
    public void Read_EntryLookup_PrefersTheExactCaseMatch()
    {
        var manifest = SingleLessonManifest("identifierref=\"R1\"", "<resource identifier=\"R1\" href=\"Lesson.html\" />");

        using var package = Zip(
            ("imsmanifest.xml", manifest),
            ("lesson.html", "lower"),
            ("Lesson.html", "Mixed"));

        var lesson = Assert.Single(Assert.Single(_reader.Read(package).Chapters).Lessons);

        Assert.Equal("Mixed", lesson.Html);
    }

    [Fact]
    public void Read_EntryLookup_FallsBackToASingleCaseInsensitiveMatch()
    {
        var manifest = SingleLessonManifest("identifierref=\"R1\"", "<resource identifier=\"R1\" href=\"lesson.html\" />");

        using var package = Zip(
            ("imsmanifest.xml", manifest),
            ("LESSON.HTML", "Upper"));

        var lesson = Assert.Single(Assert.Single(_reader.Read(package).Chapters).Lessons);

        Assert.Equal("Upper", lesson.Html);
    }

    [Fact]
    public void Read_EntryLookup_AmbiguousCaseInsensitiveMatches_YieldNoHtml()
    {
        var manifest = SingleLessonManifest("identifierref=\"R1\"", "<resource identifier=\"R1\" href=\"lesson.html\" />");

        using var package = Zip(
            ("imsmanifest.xml", manifest),
            ("Lesson.html", "<body>Mixed</body>"),
            ("LESSON.HTML", "<body>Upper</body>"));

        var lesson = Assert.Single(Assert.Single(_reader.Read(package).Chapters).Lessons);

        Assert.Null(lesson.Html);
    }

    [Fact]
    public void Read_PackageRelativeImages_AreRemovedWhileHostedOnesAreKept()
    {
        var manifest = SingleLessonManifest("identifierref=\"R1\"", "<resource identifier=\"R1\" href=\"lesson.html\" />");

        using var package = Zip(
            ("imsmanifest.xml", manifest),
            ("lesson.html", "<html><body><p>Intro</p><img src=\"images/diagram.png\" alt=\"Diagram\"><img src=\"/images/other.png\">"
                + "<img src=\"data:image/png;base64,AAAA\"><img src=\"https://cdn.example.com/a.png\" alt=\"Hosted\">"
                + "<img src=\"//cdn.example.com/b.png\"><p>After<img></p></body></html>"));

        var lesson = Assert.Single(Assert.Single(_reader.Read(package).Chapters).Lessons);

        Assert.Equal("<p>Intro</p><img src=\"https://cdn.example.com/a.png\" alt=\"Hosted\"><img src=\"//cdn.example.com/b.png\"><p>After</p>", lesson.Html);
    }

    [Fact]
    public void Read_ScriptAndIframeLaunch_IsClassifiedAsLaunchPackage()
    {
        var manifest = SingleLessonManifest("identifierref=\"R1\"", "<resource identifier=\"R1\" href=\"index.html\" />");

        using var package = Zip(
            ("imsmanifest.xml", manifest),
            ("index.html", "<html><body><iframe src=\"https://cdn.example.com/embed\"></iframe><script src=\"https://cdn.example.com/boot.js\"></script></body></html>"));

        var outline = _reader.Read(package);

        Assert.Equal(ScormPackageKind.Launch, outline.Kind);
        Assert.Equal("index.html", outline.LaunchPath);
        Assert.Equal("Lesson", outline.LaunchTitle);
        Assert.Equal("<iframe src=\"https://cdn.example.com/embed\"></iframe><script src=\"https://cdn.example.com/boot.js\"></script>", Assert.Single(Assert.Single(outline.Chapters).Lessons).Html);
    }

    private static string SingleLessonManifest(string itemAttributes, string resources, string resourcesAttributes = "") => $$"""
        <?xml version="1.0"?>
        <manifest identifier="M1" xmlns="http://www.imsglobal.org/xsd/imscp_v1p1">
          <organizations default="O">
            <organization identifier="O">
              <title>Course</title>
              <item identifier="A" {{itemAttributes}}><title>Lesson</title></item>
            </organization>
          </organizations>
          <resources {{resourcesAttributes}}>{{resources}}</resources>
        </manifest>
        """;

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
