using EpubReaderSharp.Sample.Models;

namespace EpubReaderSharp.Sample.Services;

public interface ISampleFontCatalogService
{
	IReadOnlyList<SampleFontOption> GetFonts();

	Task<string> BuildEmbeddedFontCssAsync(SampleFontOption font, CancellationToken cancellationToken = default);
}
