namespace EpubReaderSharp.Sample.Models;

public sealed record SampleBookCatalogItem(
	string FileName,
	string DisplayTitle,
	string DisplayAuthor,
	string SourcePage,
	string DownloadUrl);
