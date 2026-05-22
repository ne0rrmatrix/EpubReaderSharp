using System.Collections.Frozen;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace EpubReaderSharp;

public static partial class EpubPaginationService
{
	static readonly Regex htmlTagRegex = new("<[^>]+>", RegexOptions.Compiled);
	static readonly Regex wrappedBlockRegex = new(
		"^(?<open><(?<tag>[A-Za-z0-9]+)(?:\\s[^>]*)?>)(?<content>.*)(?<close></\\k<tag>>)$",
		RegexOptions.Compiled | RegexOptions.Singleline);
	static readonly FrozenSet<string> containerTags = new[] { "section", "article", "main", "div" }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

	public static IReadOnlyList<EpubPageSlice> Paginate(EpubBook book, EpubReaderSettings settings, EpubViewportMetrics? viewport = null)
	{
		ArgumentNullException.ThrowIfNull(book);
		ArgumentNullException.ThrowIfNull(settings);

		var pages = new List<EpubPageSlice>();
		for (var sectionIndex = 0; sectionIndex < book.Sections.Count; sectionIndex++)
		{
			var section = book.Sections[sectionIndex];
			var pageFragments = settings.UsePagedLayout
				? SplitIntoPageFragments(section.HtmlContent, settings.FontSizePercent, viewport)
				: [section.HtmlContent];
			var sectionPageCount = pageFragments.Count;
			for (var sectionPageIndex = 0; sectionPageIndex < sectionPageCount; sectionPageIndex++)
			{
				pages.Add(new EpubPageSlice(section, pageFragments[sectionPageIndex], sectionIndex, sectionPageIndex, sectionPageCount));
			}
		}

		return pages;
	}

	public static IReadOnlyDictionary<string, int> EstimateSectionPageCounts(EpubBook book, EpubReaderSettings settings, EpubViewportMetrics? viewport = null)
	{
		ArgumentNullException.ThrowIfNull(book);
		ArgumentNullException.ThrowIfNull(settings);

		return Paginate(book, settings, viewport)
			.GroupBy(page => page.Section.Id, StringComparer.Ordinal)
			.ToDictionary(group => group.Key, group => Math.Max(1, group.Count()), StringComparer.Ordinal);
	}

	static IReadOnlyList<string> SplitIntoPageFragments(string htmlContent, double fontSizePercent, EpubViewportMetrics? viewport)
	{
		var blocks = ExtractPaginationBlocks(htmlContent);
		if (blocks.Count == 0)
		{
			return [htmlContent];
		}

		var pageCapacity = GetPageCharacterCapacity(fontSizePercent, viewport);
		var pages = new List<string>();
		var builder = new StringBuilder();
		var currentLength = 0;
		foreach (var block in blocks)
		{
			var fragments = EstimateContentLength(block) > pageCapacity * 1.35
				? SplitOversizedBlock(block, pageCapacity)
				: [block];
			foreach (var fragment in fragments)
			{
				var fragmentLength = EstimateContentLength(fragment);
				if (builder.Length > 0 && currentLength + fragmentLength > pageCapacity)
				{
					pages.Add(builder.ToString());
					builder.Clear();
					currentLength = 0;
				}

				builder.Append(fragment);
				currentLength += fragmentLength;
			}
		}

		if (builder.Length > 0)
		{
			pages.Add(builder.ToString());
		}

		return pages.Count == 0 ? [htmlContent] : pages;
	}

	static IReadOnlyList<string> ExtractPaginationBlocks(string htmlContent)
	{
		if (string.IsNullOrWhiteSpace(htmlContent))
		{
			return [];
		}

		try
		{
			var document = XDocument.Parse($"<root>{htmlContent}</root>", LoadOptions.PreserveWhitespace);
			var blocks = new List<string>();
			foreach (var node in document.Root!.Nodes())
			{
				AppendNodeBlocks(node, blocks);
			}

			return blocks.Count == 0 ? [htmlContent] : blocks;
		}
		catch
		{
			return [htmlContent];
		}
	}

	static void AppendNodeBlocks(XNode node, ICollection<string> blocks)
	{
		switch (node)
		{
			case XText textNode when !string.IsNullOrWhiteSpace(textNode.Value):
				blocks.Add(WebUtility.HtmlEncode(textNode.Value));
				break;
			case XCData cdataNode when !string.IsNullOrWhiteSpace(cdataNode.Value):
				blocks.Add(cdataNode.ToString(SaveOptions.DisableFormatting));
				break;
			case XElement element when ShouldExpandContainer(element):
				foreach (var childNode in element.Nodes())
				{
					AppendNodeBlocks(childNode, blocks);
				}
				break;
			case XElement element:
				blocks.Add(element.ToString(SaveOptions.DisableFormatting));
				break;
		}
	}

	static bool ShouldExpandContainer(XElement element)
	{
		return containerTags.Contains(element.Name.LocalName)
			&& !element.Attributes().Any(attribute => attribute.Name.LocalName is "id" or "href")
			&& element.Elements().Any();
	}

	static IReadOnlyList<string> SplitOversizedBlock(string block, int pageCapacity)
	{
		var match = wrappedBlockRegex.Match(block);
		if (!match.Success)
		{
			return [block];
		}

		var innerContent = match.Groups["content"].Value;
		if (innerContent.Contains('<', StringComparison.Ordinal))
		{
			return [block];
		}

		var normalizedText = NormalizeWhitespace(WebUtility.HtmlDecode(innerContent));
		if (string.IsNullOrWhiteSpace(normalizedText))
		{
			return [block];
		}

		var segments = SplitText(normalizedText, Math.Max(250, pageCapacity - 120));
		if (segments.Count <= 1)
		{
			return [block];
		}

		var openTag = match.Groups["open"].Value;
		var closeTag = match.Groups["close"].Value;
		return segments
			.Select(segment => $"{openTag}{WebUtility.HtmlEncode(segment)}{closeTag}")
			.ToArray();
	}

	static IReadOnlyList<string> SplitText(string text, int capacity)
	{
		var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		var segments = new List<string>();
		var builder = new StringBuilder();
		foreach (var word in words)
		{
			if (builder.Length > 0 && builder.Length + word.Length + 1 > capacity)
			{
				segments.Add(builder.ToString());
				builder.Clear();
			}

			if (builder.Length > 0)
			{
				builder.Append(' ');
			}

			builder.Append(word);
		}

		if (builder.Length > 0)
		{
			segments.Add(builder.ToString());
		}

		return segments;
	}

	static int GetPageCharacterCapacity(double fontSizePercent, EpubViewportMetrics? viewport)
	{
		var clampedFontSize = Math.Clamp(fontSizePercent, 75, 250);
		if (viewport?.HasArea ?? false)
		{
			var fontSizePx = 16d * (clampedFontSize / 100d);
			var availableWidth = Math.Max(180d, viewport.Width - 72d);
			var availableHeight = Math.Max(220d, viewport.Height - 160d);
			var charsPerLine = Math.Max(14d, availableWidth / (fontSizePx * 0.56d));
			var linesPerPage = Math.Max(7d, availableHeight / (fontSizePx * 1.72d));
			return Math.Max(500, (int)Math.Round(charsPerLine * linesPerPage * 0.88d));
		}

		return Math.Max(900, (int)Math.Round(2400 * (100d / clampedFontSize)));
	}

	static int EstimateContentLength(string htmlContent)
	{
		var withoutTags = htmlTagRegex.Replace(htmlContent, " ");
		return NormalizeWhitespace(WebUtility.HtmlDecode(withoutTags)).Length;
	}

	static string NormalizeWhitespace(string value)
	{
		return string.IsNullOrWhiteSpace(value)
			? string.Empty
			: string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
	}
}

public sealed record EpubPageSlice(
	EpubSection Section,
	string PageHtmlContent,
	int SectionIndex,
	int SectionPageIndex,
	int SectionPageCount);
