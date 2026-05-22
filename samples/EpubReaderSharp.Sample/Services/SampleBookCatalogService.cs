using System.Text.Json;
using EpubReaderSharp.Sample.Models;

namespace EpubReaderSharp.Sample.Services;

public sealed class SampleBookCatalogService : ISampleBookCatalogService
{
	static readonly JsonSerializerOptions serializerOptions = new()
	{
		PropertyNameCaseInsensitive = true
	};

	sealed record BookManifestEntry(string Title, string SourcePage, string DownloadUrl, string FileName);

	public async Task<IReadOnlyList<SampleBookCatalogItem>> GetBooksAsync(CancellationToken cancellationToken = default)
	{
		await using var manifestStream = await FileSystem.OpenAppPackageFileAsync("books/manifest.json");
		var manifestEntries = await JsonSerializer.DeserializeAsync<List<BookManifestEntry>>(manifestStream, serializerOptions, cancellationToken) ?? [];
		return manifestEntries
			.Select(MapCatalogItem)
			.OrderBy(book => book.DisplayTitle, StringComparer.CurrentCultureIgnoreCase)
			.ToArray();
	}

	public async Task<Stream> OpenBookStreamAsync(SampleBookCatalogItem book, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(book);
		cancellationToken.ThrowIfCancellationRequested();
		return await FileSystem.OpenAppPackageFileAsync($"books/{book.FileName}");
	}

	static SampleBookCatalogItem MapCatalogItem(BookManifestEntry manifestEntry)
	{
		var cleanedTitle = manifestEntry.Title.Replace(" - Free ebook download", string.Empty, StringComparison.Ordinal);
		var separator = cleanedTitle.LastIndexOf(", by ", StringComparison.OrdinalIgnoreCase);
		if (separator < 0)
		{
			return new SampleBookCatalogItem(manifestEntry.FileName, cleanedTitle, "Standard Ebooks", manifestEntry.SourcePage, manifestEntry.DownloadUrl);
		}

		return new SampleBookCatalogItem(
			manifestEntry.FileName,
			cleanedTitle[..separator],
			cleanedTitle[(separator + 5)..],
			manifestEntry.SourcePage,
			manifestEntry.DownloadUrl);
	}
}
