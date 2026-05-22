using EpubReaderSharp.Sample.Models;

namespace EpubReaderSharp.Sample.Services;

public sealed class SampleFontCatalogService : ISampleFontCatalogService
{
	const string sansSerif = "sans-serif";

	readonly IReadOnlyList<SampleFontOption> fonts =
	[
		new("Georgia", "georgia.ttf", "ReaderGeorgia", "serif"),
		new("Helvetica", "Helvetica.ttf", "ReaderHelvetica", sansSerif),
		new("Open Sans", "OpenSans-Regular.ttf", "ReaderOpenSans", sansSerif),
		new("OpenDyslexic", "OpenDyslexic3-Regular.ttf", "ReaderOpenDyslexic", sansSerif),
		new("Verdana", "verdana.ttf", "ReaderVerdana", sansSerif),
		new("Tahoma", "tahoma.ttf", "ReaderTahoma", sansSerif),
		new("Trebuchet MS", "trebuc.ttf", "ReaderTrebuchet", sansSerif),
		new("Times New Roman", "times.ttf", "ReaderTimes", "serif"),
		new("Arial", "arial.ttf", "ReaderArial", sansSerif),
		new("Courier New", "cour.ttf", "ReaderCourier", "monospace"),
		new("Comic Sans MS", "comic.ttf", "ReaderComicSans", "cursive")
	];

	readonly Dictionary<string, string> cssCache = new(StringComparer.OrdinalIgnoreCase);

	public IReadOnlyList<SampleFontOption> GetFonts()
	{
		return fonts;
	}

	public async Task<string> BuildEmbeddedFontCssAsync(SampleFontOption font, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(font);
		if (cssCache.TryGetValue(font.AssetName, out var cachedCss))
		{
			return cachedCss;
		}

		await using var fontStream = await FileSystem.OpenAppPackageFileAsync($"fonts/{font.AssetName}");
		using var memoryStream = new MemoryStream();
		await fontStream.CopyToAsync(memoryStream, cancellationToken);
		var base64 = Convert.ToBase64String(memoryStream.ToArray());
		var css = $$"""
@font-face {
	font-family: '{{font.CssFontFamily}}';
	src: url(data:font/ttf;base64,{{base64}}) format('truetype');
	font-display: swap;
}
""";

		cssCache[font.AssetName] = css;
		return css;
	}
}
