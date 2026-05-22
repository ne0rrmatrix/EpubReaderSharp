using System.IO.Compression;
using System.Xml.Linq;

namespace EpubReaderSharp;

public sealed class EpubArchiveBookLoader : IEpubBookArchiveLoader
{
	static readonly XNamespace containerNamespace = "urn:oasis:names:tc:opendocument:xmlns:container";
	static readonly XNamespace dcNamespace = "http://purl.org/dc/elements/1.1/";
	static readonly XNamespace opfNamespace = "http://www.idpf.org/2007/opf";

	sealed record ManifestItem(string Id, string FullPath, string MediaType, string Properties);

	public async Task<EpubBook> LoadAsync(Stream archiveStream, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(archiveStream);
		cancellationToken.ThrowIfCancellationRequested();

		using var archive = new ZipArchive(archiveStream, ZipArchiveMode.Read, leaveOpen: false);
		var packagePath = await GetPackagePathAsync(archive, cancellationToken);
		var packageDocument = await LoadXmlDocumentAsync(archive, packagePath, cancellationToken);
		var manifestItems = ReadManifestItems(packageDocument, packagePath);
		var sections = await ReadSectionsAsync(archive, packageDocument, manifestItems, cancellationToken);
		var tableOfContents = await ReadTableOfContentsAsync(archive, manifestItems, sections, cancellationToken);
		var fallbackTableOfContents = sections
			.Select(section => new EpubTocEntry(section.Id, section.Title, section.Id))
			.ToArray();

		return new EpubBook(
			GetMetadataValue(packageDocument, "identifier") ?? packagePath,
			GetMetadataValue(packageDocument, "title") ?? "Untitled EPUB",
			GetMetadataValue(packageDocument, "creator") ?? "Unknown author",
			sections,
			tableOfContents.Count == 0 ? fallbackTableOfContents : tableOfContents);
	}

	static async Task<string> GetPackagePathAsync(ZipArchive archive, CancellationToken cancellationToken)
	{
		var containerDocument = await LoadXmlDocumentAsync(archive, "META-INF/container.xml", cancellationToken);
		var packagePath = containerDocument
			.Root?
			.Element(containerNamespace + "rootfiles")?
			.Elements(containerNamespace + "rootfile")
			.Select(rootFile => rootFile.Attribute("full-path")?.Value)
			.FirstOrDefault(path => !string.IsNullOrWhiteSpace(path));

		if (string.IsNullOrWhiteSpace(packagePath))
		{
			throw new InvalidOperationException("The EPUB archive does not contain a valid package document path.");
		}

		return packagePath;
	}

	static async Task<XDocument> LoadXmlDocumentAsync(ZipArchive archive, string entryPath, CancellationToken cancellationToken)
	{
		var entry = archive.GetEntry(entryPath) ?? throw new InvalidOperationException($"The EPUB archive is missing '{entryPath}'.");
		await using var entryStream = await entry.OpenAsync(cancellationToken);
		return await XDocument.LoadAsync(entryStream, LoadOptions.PreserveWhitespace, cancellationToken);
	}

	static Dictionary<string, ManifestItem> ReadManifestItems(XDocument packageDocument, string packagePath)
	{
		var manifest = packageDocument.Root?.Element(opfNamespace + "manifest")
			?? throw new InvalidOperationException("The EPUB package document is missing a manifest.");
		var items = new Dictionary<string, ManifestItem>(StringComparer.Ordinal);

		foreach (var itemElement in manifest.Elements(opfNamespace + "item"))
		{
			var id = itemElement.Attribute("id")?.Value;
			var href = itemElement.Attribute("href")?.Value;
			if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(href))
			{
				continue;
			}

			items[id] = new ManifestItem(
				id,
				ResolveArchivePath(packagePath, href),
				itemElement.Attribute("media-type")?.Value ?? string.Empty,
				itemElement.Attribute("properties")?.Value ?? string.Empty);
		}

		return items;
	}

	static async Task<IReadOnlyList<EpubSection>> ReadSectionsAsync(
		ZipArchive archive,
		XDocument packageDocument,
		IReadOnlyDictionary<string, ManifestItem> manifestItems,
		CancellationToken cancellationToken)
	{
		var spine = packageDocument.Root?.Element(opfNamespace + "spine")
			?? throw new InvalidOperationException("The EPUB package document is missing a spine.");
		var sections = new List<EpubSection>();

		foreach (var itemRef in spine.Elements(opfNamespace + "itemref"))
		{
			cancellationToken.ThrowIfCancellationRequested();
			var idRef = itemRef.Attribute("idref")?.Value;
			if (string.IsNullOrWhiteSpace(idRef) || !manifestItems.TryGetValue(idRef, out var manifestItem))
			{
				continue;
			}

			if (!manifestItem.MediaType.Contains("html", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			var sectionDocument = await LoadXmlDocumentAsync(archive, manifestItem.FullPath, cancellationToken);
			await InlineLocalResourcesAsync(archive, sectionDocument, manifestItem.FullPath, manifestItems, cancellationToken);
			var sectionTitle = ExtractSectionTitle(sectionDocument, manifestItem.Id);
			sections.Add(new EpubSection(manifestItem.Id, sectionTitle, ExtractBodyMarkup(sectionDocument)));
		}

		if (sections.Count == 0)
		{
			throw new InvalidOperationException("The EPUB archive does not contain any readable HTML spine items.");
		}

		return sections;
	}

	static async Task InlineLocalResourcesAsync(
		ZipArchive archive,
		XDocument sectionDocument,
		string sectionPath,
		IReadOnlyDictionary<string, ManifestItem> manifestItems,
		CancellationToken cancellationToken)
	{
		var pathToManifestItem = manifestItems.Values.ToDictionary(item => item.FullPath, item => item, StringComparer.OrdinalIgnoreCase);
		var body = FindFirstElement(sectionDocument, "body");
		if (body is null)
		{
			return;
		}

		foreach (var element in body.DescendantsAndSelf())
		{
			cancellationToken.ThrowIfCancellationRequested();
			await RewriteReferenceAttributeAsync(archive, element, sectionPath, pathToManifestItem, "src", cancellationToken);
			await RewriteReferenceAttributeAsync(archive, element, sectionPath, pathToManifestItem, "href", cancellationToken);
			await RewriteReferenceAttributeAsync(archive, element, sectionPath, pathToManifestItem, "poster", cancellationToken);
			await RewriteReferenceAttributeAsync(archive, element, sectionPath, pathToManifestItem, "data", cancellationToken);
			await RewriteReferenceAttributeAsync(archive, element, sectionPath, pathToManifestItem, "{http://www.w3.org/1999/xlink}href", cancellationToken);
		}
	}

	static async Task RewriteReferenceAttributeAsync(
		ZipArchive archive,
		XElement element,
		string sectionPath,
		IReadOnlyDictionary<string, ManifestItem> pathToManifestItem,
		string attributeName,
		CancellationToken cancellationToken)
	{
		var attribute = element.Attribute(attributeName);
		if (attribute is null || string.IsNullOrWhiteSpace(attribute.Value) || !ShouldRewriteAttributeForElement(element, attributeName) || !ShouldInlineResource(attribute.Value))
		{
			return;
		}

		var originalValue = attribute.Value.Trim();
		var fragment = GetFragment(originalValue);
		var resolvedPath = ResolveArchivePath(sectionPath, RemoveFragment(originalValue));
		var entry = archive.GetEntry(resolvedPath);
		if (entry is null)
		{
			return;
		}

		await using var entryStream = await entry.OpenAsync(cancellationToken);
		using var memoryStream = new MemoryStream();
		await entryStream.CopyToAsync(memoryStream, cancellationToken);
		var mediaType = pathToManifestItem.TryGetValue(resolvedPath, out var manifestItem)
			? manifestItem.MediaType
			: GetMediaTypeFromExtension(resolvedPath);
		var dataUri = $"data:{mediaType};base64,{Convert.ToBase64String(memoryStream.ToArray())}";
		attribute.Value = fragment is null ? dataUri : $"{dataUri}#{fragment}";
	}

	static async Task<IReadOnlyList<EpubTocEntry>> ReadTableOfContentsAsync(
		ZipArchive archive,
		IReadOnlyDictionary<string, ManifestItem> manifestItems,
		IReadOnlyList<EpubSection> sections,
		CancellationToken cancellationToken)
	{
		var navItem = manifestItems.Values.FirstOrDefault(item => item.Properties.Contains("nav", StringComparison.OrdinalIgnoreCase));
		if (navItem is null)
		{
			return [];
		}

		var pathToSectionId = sections.ToDictionary(
			section => manifestItems[section.Id].FullPath,
			section => section.Id,
			StringComparer.OrdinalIgnoreCase);
		var navDocument = await LoadXmlDocumentAsync(archive, navItem.FullPath, cancellationToken);
		var tocNav = navDocument
			.Descendants()
			.FirstOrDefault(element =>
				element.Name.LocalName == "nav" &&
				(element.Attributes().Any(attribute => attribute.Name.LocalName == "type" && attribute.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains("toc", StringComparer.OrdinalIgnoreCase)) ||
				 string.Equals(element.Attribute("role")?.Value, "doc-toc", StringComparison.OrdinalIgnoreCase) ||
				 string.Equals(element.Attribute("id")?.Value, "toc", StringComparison.OrdinalIgnoreCase)));

		var orderedList = tocNav?.Elements().FirstOrDefault(element => element.Name.LocalName == "ol");
		return orderedList is null
			? []
			: ParseTocEntries(orderedList, navItem.FullPath, pathToSectionId);
	}

	static IReadOnlyList<EpubTocEntry> ParseTocEntries(XElement orderedList, string navPath, IReadOnlyDictionary<string, string> pathToSectionId)
	{
		var entries = new List<EpubTocEntry>();
		foreach (var listItem in orderedList.Elements().Where(element => element.Name.LocalName == "li"))
		{
			var link = listItem.Elements().FirstOrDefault(element => element.Name.LocalName == "a");
			if (link is null)
			{
				continue;
			}

			var href = link.Attribute("href")?.Value;
			if (string.IsNullOrWhiteSpace(href))
			{
				continue;
			}

			var fragmentId = GetFragment(href);
			var resolvedPath = ResolveArchivePath(navPath, RemoveFragment(href));
			var sectionPath = RemoveFragment(resolvedPath);
			if (!pathToSectionId.TryGetValue(sectionPath, out var sectionId))
			{
				continue;
			}

			var childList = listItem.Elements().FirstOrDefault(element => element.Name.LocalName == "ol");
			var title = NormalizeWhitespace(link.Value);
			var childEntries = childList is null
				? []
				: ParseTocEntries(childList, navPath, pathToSectionId);
			var entryId = href.Replace('#', '-').Replace('/', '-');
			entries.Add(new EpubTocEntry(entryId, string.IsNullOrWhiteSpace(title) ? sectionId : title, sectionId, fragmentId, childEntries));
		}

		return entries;
	}

	static string ExtractSectionTitle(XDocument sectionDocument, string fallbackTitle)
	{
		var body = FindFirstElement(sectionDocument, "body");
		var heading = body?
			.Descendants()
			.FirstOrDefault(element => element.Name.LocalName is "h1" or "h2" or "h3");
		var title = heading?.Value;
		if (string.IsNullOrWhiteSpace(title))
		{
			title = FindFirstElement(sectionDocument, "title")?.Value;
		}

		title = NormalizeWhitespace(title);
		return string.IsNullOrWhiteSpace(title) ? fallbackTitle : title;
	}

	static string ExtractBodyMarkup(XDocument sectionDocument)
	{
		var body = FindFirstElement(sectionDocument, "body");
		if (body is null)
		{
			return sectionDocument.Root?.ToString(SaveOptions.DisableFormatting) ?? string.Empty;
		}

		var markup = string.Concat(body.Nodes().Select(node => node.ToString(SaveOptions.DisableFormatting)));
		return string.IsNullOrWhiteSpace(markup) ? body.ToString(SaveOptions.DisableFormatting) : markup;
	}

	static XElement? FindFirstElement(XContainer document, string localName)
	{
		return document.Descendants().FirstOrDefault(element => element.Name.LocalName == localName);
	}

	static string? GetMetadataValue(XDocument packageDocument, string elementName)
	{
		var metadata = packageDocument.Root?.Element(opfNamespace + "metadata");
		var value = metadata?.Elements(dcNamespace + elementName).Select(element => NormalizeWhitespace(element.Value)).FirstOrDefault(entry => !string.IsNullOrWhiteSpace(entry));
		return string.IsNullOrWhiteSpace(value) ? null : value;
	}

	static string ResolveArchivePath(string basePath, string relativePath)
	{
		var baseDirectory = GetDirectoryPath(basePath);
		var baseUri = new Uri($"https://epub.local/{baseDirectory}", UriKind.Absolute);
		var resolvedUri = new Uri(baseUri, relativePath);
		return Uri.UnescapeDataString(resolvedUri.AbsolutePath.TrimStart('/'));
	}

	static string GetDirectoryPath(string path)
	{
		var normalizedPath = path.Replace('\\', '/');
		var separatorIndex = normalizedPath.LastIndexOf('/');
		if (separatorIndex < 0)
		{
			return string.Empty;
		}

		return normalizedPath[..(separatorIndex + 1)];
	}

	static string RemoveFragment(string path)
	{
		var fragmentIndex = path.IndexOf('#', StringComparison.Ordinal);
		return fragmentIndex >= 0 ? path[..fragmentIndex] : path;
	}

	static string? GetFragment(string path)
	{
		var fragmentIndex = path.IndexOf('#', StringComparison.Ordinal);
		return fragmentIndex >= 0 && fragmentIndex < path.Length - 1 ? path[(fragmentIndex + 1)..] : null;
	}

	static string NormalizeWhitespace(string? value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return string.Empty;
		}

		return string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
	}

	static bool ShouldInlineResource(string value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return false;
		}

		var trimmedValue = value.Trim();
		if (trimmedValue.StartsWith('#'))
		{
			return false;
		}

		if (trimmedValue.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}

		return !Uri.TryCreate(trimmedValue, UriKind.Absolute, out _);
	}

	static bool ShouldRewriteAttributeForElement(XElement element, string attributeName)
	{
		if (attributeName is "src" or "poster" or "data")
		{
			return true;
		}

		if (attributeName is not "href" && attributeName is not "{http://www.w3.org/1999/xlink}href")
		{
			return false;
		}

		return element.Name.LocalName is "img" or "image" or "link" or "source" or "audio" or "video" or "object" or "embed" or "use";
	}

	static string GetMediaTypeFromExtension(string path)
	{
		var extension = Path.GetExtension(path);
		return extension.ToLowerInvariant() switch
		{
			".png" => "image/png",
			".jpg" or ".jpeg" => "image/jpeg",
			".gif" => "image/gif",
			".webp" => "image/webp",
			".svg" => "image/svg+xml",
			".css" => "text/css",
			".ttf" => "font/ttf",
			".otf" => "font/otf",
			".woff" => "font/woff",
			".woff2" => "font/woff2",
			_ => "application/octet-stream"
		};
	}
}
