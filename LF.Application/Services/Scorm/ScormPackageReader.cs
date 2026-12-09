using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using LF.Application.Common.Exceptions;
using LF.Application.ModelDto.Scorm;

namespace LF.Application.Services.Scorm;

internal sealed class ScormPackageReader : IScormPackageReader
{
    private const string Untitled = "Untitled";

    private static readonly HtmlParser HtmlParser = new();

    public ScormPackageReadResult Read(Stream package)
    {
        ArgumentNullException.ThrowIfNull(package);

        using var buffer = BufferPackage(package);
        try
        {
            using var archive = new ZipArchive(buffer, ZipArchiveMode.Read, leaveOpen: true);
            return ReadArchive(archive);
        }
        catch (InvalidScormPackageException)
        {
            throw;
        }
        catch (InvalidDataException)
        {
            throw new InvalidScormPackageException("SCORM package is not a valid zip archive.");
        }
        catch (XmlException)
        {
            throw new InvalidScormPackageException("SCORM manifest is not valid XML.");
        }
    }

    private static MemoryStream BufferPackage(Stream package)
    {
        if (package.CanSeek && package.Length > ScormPackageLimits.MaxPackageBytes)
            throw new InvalidScormPackageException("SCORM package is too large.");

        var buffer = new MemoryStream();
        try
        {
            var chunk = new byte[81920];
            long total = 0;
            int read;
            while ((read = package.Read(chunk, 0, chunk.Length)) > 0)
            {
                total += read;
                if (total > ScormPackageLimits.MaxPackageBytes)
                    throw new InvalidScormPackageException("SCORM package is too large.");

                buffer.Write(chunk, 0, read);
            }

            buffer.Position = 0;
            return buffer;
        }
        catch
        {
            buffer.Dispose();
            throw;
        }
    }

    private static ScormPackageReadResult ReadArchive(ZipArchive archive)
    {
        if (archive.Entries.Count > ScormPackageLimits.MaxEntries)
            throw new InvalidScormPackageException("SCORM package contains too many files.");

        foreach (var entry in archive.Entries)
        {
            if (IsUnsafeEntryName(entry.FullName))
                throw new InvalidScormPackageException("SCORM package contains an unsafe path.");
        }

        var (manifestPath, packageRoot) = FindManifest(archive);
        long bytesRead = 0;
        var manifest = LoadManifest(archive, manifestPath, ref bytesRead);

        var organizations = Child(manifest, "organizations")
            ?? throw new InvalidScormPackageException("SCORM manifest has no organization.");
        var organizationList = Children(organizations, "organization").ToList();
        if (organizationList.Count == 0)
            throw new InvalidScormPackageException("SCORM manifest has no organization.");

        var defaultId = Attribute(organizations, "default");
        var organization = organizationList.FirstOrDefault(org =>
                string.Equals(Attribute(org, "identifier"), defaultId, StringComparison.Ordinal))
            ?? organizationList[0];

        var resourcesElement = Child(manifest, "resources");
        var resources = IndexResources(resourcesElement);
        var manifestBase = Attribute(manifest, "base");
        var resourcesBase = resourcesElement is null ? null : Attribute(resourcesElement, "base");

        var chapters = new List<ScormChapterOutline>();
        var lessonCount = 0;
        long htmlBytes = 0;
        string? launchPath = null;
        string? launchTitle = null;
        var requiresLaunchRuntime = false;

        foreach (var item in Children(organization, "item"))
        {
            var lessons = new List<ScormLessonOutline>();
            CollectLessons(item, archive, packageRoot, resources, resourcesBase, manifestBase, lessons, ref bytesRead, ref htmlBytes,
                ref launchPath, ref launchTitle, ref requiresLaunchRuntime, depth: 1);

            if (lessons.Count == 0)
                continue;

            lessonCount += lessons.Count;
            chapters.Add(new ScormChapterOutline
            {
                Title = ItemTitle(item),
                Lessons = lessons,
            });

            if (chapters.Count > ScormPackageLimits.MaxChapters || lessonCount > ScormPackageLimits.MaxLessons)
                throw new InvalidScormPackageException("SCORM package has too many chapters or lessons.");
        }

        if (lessonCount == 0)
            throw new InvalidScormPackageException("SCORM package does not contain any lessons.");

        return new ScormPackageReadResult
        {
            Kind = requiresLaunchRuntime && !string.IsNullOrWhiteSpace(launchPath) ? ScormPackageKind.Launch : ScormPackageKind.NativeImport,
            OrganizationTitle = NullIfWhiteSpace(Child(organization, "title")?.Value),
            LomTitle = LomText(manifest, "title") ?? LomText(organization, "title"),
            LomDescription = LomText(manifest, "description") ?? LomText(organization, "description"),
            LaunchPath = launchPath,
            LaunchTitle = launchTitle,
            Chapters = chapters,
        };
    }

    // An item can launch a resource and contain child items at the same time: its own lesson comes
    // first, then its descendants. An item without a resource is a container, or at the leaves a
    // lesson without content.
    private static void CollectLessons(
        XElement item,
        ZipArchive archive,
        string packageRoot,
        IReadOnlyDictionary<string, ResourceLocation> resources,
        string? resourcesBase,
        string? manifestBase,
        List<ScormLessonOutline> lessons,
        ref long bytesRead,
        ref long htmlBytes,
        ref string? launchPath,
        ref string? launchTitle,
        ref bool requiresLaunchRuntime,
        int depth)
    {
        if (depth > ScormPackageLimits.MaxItemDepth)
            throw new InvalidScormPackageException("SCORM manifest is nested too deeply.");

        var children = Children(item, "item").ToList();
        if (children.Count == 0 || Attribute(item, "identifierref") is not null)
        {
            var lesson = ReadLesson(item, archive, packageRoot, resources, resourcesBase, manifestBase, ref bytesRead, ref htmlBytes);
            lessons.Add(lesson.Outline);
            if (launchPath is null && lesson.LaunchPath is not null)
            {
                launchPath = lesson.LaunchPath;
                launchTitle = lesson.Outline.Title;
            }

            requiresLaunchRuntime |= lesson.RequiresLaunchRuntime;
        }

        foreach (var child in children)
            CollectLessons(child, archive, packageRoot, resources, resourcesBase, manifestBase, lessons, ref bytesRead, ref htmlBytes,
                ref launchPath, ref launchTitle, ref requiresLaunchRuntime, depth + 1);
    }

    private static ScormLessonReadResult ReadLesson(
        XElement item,
        ZipArchive archive,
        string packageRoot,
        IReadOnlyDictionary<string, ResourceLocation> resources,
        string? resourcesBase,
        string? manifestBase,
        ref long bytesRead,
        ref long htmlBytes)
    {
        ScormHtmlResource? html = null;
        var identifierRef = Attribute(item, "identifierref");
        if (!string.IsNullOrEmpty(identifierRef))
            html = TryReadHtml(identifierRef, archive, packageRoot, resources, resourcesBase, manifestBase, ref bytesRead, ref htmlBytes);

        return new ScormLessonReadResult(
            new ScormLessonOutline { Title = ItemTitle(item), Html = html?.Html },
            html?.PackagePath,
            html?.RequiresLaunchRuntime == true);
    }

    private static ScormHtmlResource? TryReadHtml(
        string identifierRef,
        ZipArchive archive,
        string packageRoot,
        IReadOnlyDictionary<string, ResourceLocation> resources,
        string? resourcesBase,
        string? manifestBase,
        ref long bytesRead,
        ref long htmlBytes)
    {
        if (!resources.TryGetValue(identifierRef, out var resource) || string.IsNullOrWhiteSpace(resource.Href))
            return null;

        // xml:base is inherited down the manifest: manifest -> resources -> resource. An item's own
        // base only scopes the item subtree, so it never applies to the resource href.
        var resourceBase = Resolve(Resolve(manifestBase, resourcesBase), resource.BasePath);
        if (IsRemote(resourceBase) || IsRemote(resource.Href))
            return null;

        var relative = Resolve(resourceBase, resource.Href);
        if (IsRemote(relative))
            return null;

        if (IsDriveOrSchemePath(relative))
            throw new InvalidScormPackageException("SCORM package contains a path that escapes the package.");

        var fullPath = NormalizeZipPath(string.IsNullOrEmpty(packageRoot) ? relative : $"{packageRoot}/{relative}");
        if (!IsHtmlPath(fullPath))
            return null;

        var entry = FindEntry(archive, fullPath);
        if (entry is null)
            return null;

        var bytes = ReadEntryBytes(entry, ref bytesRead);
        var document = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
        var html = ExtractBody(document);
        if (html is not null)
            html = RemovePackageRelativeImages(html);

        if (string.IsNullOrWhiteSpace(html))
            return null;

        htmlBytes += Encoding.UTF8.GetByteCount(html);
        if (htmlBytes > ScormPackageLimits.MaxHtmlBytes)
            throw new InvalidScormPackageException("SCORM lesson HTML is too large.");

        return new ScormHtmlResource(html, fullPath, RequiresLaunchRuntime(document));
    }

    private static (string ManifestPath, string PackageRoot) FindManifest(ZipArchive archive)
    {
        string? rootManifest = null;
        string? nestedRoot = null;
        var nestedRoots = 0;

        foreach (var entry in archive.Entries)
        {
            var name = NormalizeEntryName(entry.FullName);
            if (name.Equals("imsmanifest.xml", StringComparison.OrdinalIgnoreCase))
            {
                rootManifest = name;
                continue;
            }

            var slash = name.IndexOf('/');
            if (slash > 0
                && slash == name.LastIndexOf('/')
                && name.EndsWith("/imsmanifest.xml", StringComparison.OrdinalIgnoreCase))
            {
                var folder = name[..slash];
                if (nestedRoot is null || !folder.Equals(nestedRoot, StringComparison.OrdinalIgnoreCase))
                {
                    nestedRoots++;
                    nestedRoot = folder;
                }
            }
        }

        if (rootManifest is not null)
            return (rootManifest, "");

        if (nestedRoots == 1 && nestedRoot is not null)
            return ($"{nestedRoot}/imsmanifest.xml", nestedRoot);

        throw new InvalidScormPackageException("SCORM package must contain imsmanifest.xml.");
    }

    private static XElement LoadManifest(ZipArchive archive, string manifestPath, ref long bytesRead)
    {
        var entry = FindEntry(archive, manifestPath)
            ?? throw new InvalidScormPackageException("SCORM package must contain imsmanifest.xml.");

        var bytes = ReadEntryBytes(entry, ref bytesRead);
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            MaxCharactersFromEntities = 0,
        };

        using var reader = XmlReader.Create(new MemoryStream(bytes), settings);
        var document = XDocument.Load(reader, LoadOptions.None);
        if (document.Root is null || !NameIs(document.Root, "manifest"))
            throw new InvalidScormPackageException("SCORM manifest is missing.");

        return document.Root;
    }

    private static Dictionary<string, ResourceLocation> IndexResources(XElement? resourcesElement)
    {
        var resources = new Dictionary<string, ResourceLocation>(StringComparer.Ordinal);
        if (resourcesElement is null)
            return resources;

        foreach (var resource in Children(resourcesElement, "resource"))
        {
            var identifier = Attribute(resource, "identifier");
            if (string.IsNullOrEmpty(identifier) || resources.ContainsKey(identifier))
                continue;

            resources[identifier] = new ResourceLocation(Attribute(resource, "href"), Attribute(resource, "base"));
        }

        return resources;
    }

    private static byte[] ReadEntryBytes(ZipArchiveEntry entry, ref long bytesRead)
    {
        // Declared uncompressed size can lie, so the running total of bytes actually read is the limit.
        using var entryStream = entry.Open();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = entryStream.Read(chunk, 0, chunk.Length)) > 0)
        {
            bytesRead += read;
            if (bytesRead > ScormPackageLimits.MaxUncompressedBytes)
                throw new InvalidScormPackageException("SCORM package is too large.");

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static string? ExtractBody(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return null;

        var open = html.IndexOf("<body", StringComparison.OrdinalIgnoreCase);
        if (open >= 0)
        {
            var start = html.IndexOf('>', open);
            var close = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
            if (start >= 0 && close > start)
                html = html[(start + 1)..close];
        }

        html = html.Trim();
        return html.Length == 0 ? null : html;
    }

    // Package files are not imported, so a package-relative image would resolve against the
    // application route and break. Only images hosted elsewhere (absolute http(s) or
    // protocol-relative URLs) survive; the author re-adds the others as lesson images.
    private static string RemovePackageRelativeImages(string html)
    {
        if (!html.Contains("<img", StringComparison.OrdinalIgnoreCase))
            return html;

        var body = HtmlParser.ParseDocument(html).Body;
        if (body is null)
            return html;

        var removed = false;
        foreach (var image in body.QuerySelectorAll("img"))
        {
            if (IsExternallyHosted(image.GetAttribute("src")))
                continue;

            image.Remove();
            removed = true;
        }

        return removed ? body.InnerHtml : html;
    }

    private static bool IsExternallyHosted(string? source)
    {
        if (string.IsNullOrWhiteSpace(source))
            return false;

        source = source.Trim();
        return source.StartsWith("//", StringComparison.Ordinal)
            || (Uri.TryCreate(source, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https");
    }

    private static bool RequiresLaunchRuntime(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return false;

        return html.Contains("<script", StringComparison.OrdinalIgnoreCase)
            || html.Contains("<iframe", StringComparison.OrdinalIgnoreCase)
            || html.Contains("<frame", StringComparison.OrdinalIgnoreCase)
            || html.Contains("<object", StringComparison.OrdinalIgnoreCase)
            || html.Contains("<embed", StringComparison.OrdinalIgnoreCase);
    }

    private static string ItemTitle(XElement item)
    {
        var title = Child(item, "title")?.Value.Trim();
        return string.IsNullOrWhiteSpace(title) ? Untitled : title;
    }

    private static string? LomText(XElement scope, string field)
    {
        foreach (var metadata in Children(scope, "metadata"))
        {
            foreach (var lom in Children(metadata, "lom"))
            {
                foreach (var general in Children(lom, "general"))
                {
                    var node = Child(general, field);
                    if (node is null)
                        continue;

                    var text = Children(node, "string")
                        .Concat(Children(node, "langstring"))
                        .Select(element => element.Value.Trim())
                        .FirstOrDefault(value => value.Length > 0);

                    if (!string.IsNullOrWhiteSpace(text))
                        return text;
                }
            }
        }

        return null;
    }

    private static ZipArchiveEntry? FindEntry(ZipArchive archive, string path)
    {
        ZipArchiveEntry? caseInsensitiveMatch = null;
        var ambiguous = false;

        foreach (var entry in archive.Entries)
        {
            var name = NormalizeEntryName(entry.FullName);
            if (string.Equals(name, path, StringComparison.Ordinal))
                return entry;

            if (string.Equals(name, path, StringComparison.OrdinalIgnoreCase))
            {
                // Case-insensitive lookup is only a fallback for packages authored on Windows; two
                // entries that differ by case alone are too ambiguous to choose between.
                ambiguous |= caseInsensitiveMatch is not null;
                caseInsensitiveMatch = entry;
            }
        }

        return ambiguous ? null : caseInsensitiveMatch;
    }

    private static string NormalizeZipPath(string path)
    {
        var decoded = path;
        try
        {
            decoded = Uri.UnescapeDataString(path);
        }
        catch (UriFormatException)
        {
            decoded = path;
        }

        var parts = decoded.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        var stack = new List<string>(parts.Length);
        foreach (var part in parts)
        {
            if (part == ".")
                continue;

            if (part == "..")
            {
                if (stack.Count == 0)
                    throw new InvalidScormPackageException("SCORM package contains a path that escapes the package.");

                stack.RemoveAt(stack.Count - 1);
                continue;
            }

            stack.Add(part);
        }

        return string.Join('/', stack);
    }

    private static bool IsUnsafeEntryName(string name)
    {
        var normalized = name.Replace('\\', '/');
        if (normalized.StartsWith('/') || IsDriveOrSchemePath(normalized))
            return true;

        return normalized.Split('/', StringSplitOptions.RemoveEmptyEntries).Any(part => part == "..");
    }

    private static bool IsHtmlPath(string path)
    {
        var extension = Path.GetExtension(path);
        return extension.Equals(".html", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".htm", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsRemote(string href) =>
        href.Contains("://", StringComparison.Ordinal) || href.StartsWith("//", StringComparison.Ordinal);

    private static bool IsDriveOrSchemePath(string href)
    {
        var slash = href.IndexOfAny(['/', '\\']);
        var colon = href.IndexOf(':');
        return colon >= 0 && (slash < 0 || colon < slash);
    }

    // RFC 3986 base resolution for path references: a base that names a file ("content/page.html")
    // only contributes its directory, and a reference starting with "/" replaces the whole path.
    private static string Resolve(string? baseUri, string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
            return baseUri?.Trim() ?? "";

        reference = StripQueryAndFragment(reference.Trim());
        if (reference.StartsWith('/'))
            return reference.TrimStart('/');

        if (string.IsNullOrWhiteSpace(baseUri))
            return reference;

        var trimmedBase = StripQueryAndFragment(baseUri.Trim());
        var lastSlash = trimmedBase.LastIndexOf('/');
        return lastSlash >= 0 ? trimmedBase[..(lastSlash + 1)] + reference : reference;
    }

    private static string StripQueryAndFragment(string href)
    {
        var cut = href.IndexOfAny(['?', '#']);
        return cut >= 0 ? href[..cut] : href;
    }

    private static string NormalizeEntryName(string name) => name.Replace('\\', '/').TrimStart('/');

    private static string? NullIfWhiteSpace(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static bool NameIs(XElement element, string localName) =>
        element.Name.LocalName.Equals(localName, StringComparison.OrdinalIgnoreCase);

    private static XElement? Child(XElement parent, string localName) =>
        parent.Elements().FirstOrDefault(element => NameIs(element, localName));

    private static IEnumerable<XElement> Children(XElement parent, string localName) =>
        parent.Elements().Where(element => NameIs(element, localName));

    private static string? Attribute(XElement element, string localName) =>
        element.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName.Equals(localName, StringComparison.OrdinalIgnoreCase))?.Value;

    private sealed record ResourceLocation(string? Href, string? BasePath);
    private sealed record ScormHtmlResource(string Html, string PackagePath, bool RequiresLaunchRuntime);
    private sealed record ScormLessonReadResult(ScormLessonOutline Outline, string? LaunchPath, bool RequiresLaunchRuntime);
}
