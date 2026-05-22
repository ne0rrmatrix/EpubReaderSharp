namespace EpubReaderSharp.Sample.Models;

public sealed record SampleFontOption(
	string DisplayName,
	string AssetName,
	string CssFontFamily,
	string FallbackFontFamily)
{
	public string CssFontStack => $"'{CssFontFamily}', {FallbackFontFamily}";
}
