using EpubReaderSharp.Sample.Models;

namespace EpubReaderSharp.Sample.Services;

public interface ISampleBookCatalogService
{
	Task<IReadOnlyList<SampleBookCatalogItem>> GetBooksAsync(CancellationToken cancellationToken = default);

	Task<Stream> OpenBookStreamAsync(SampleBookCatalogItem book, CancellationToken cancellationToken = default);
}
