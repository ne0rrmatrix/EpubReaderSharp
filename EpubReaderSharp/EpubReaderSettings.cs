namespace EpubReaderSharp;

public sealed record EpubReaderSettings(
	double FontSizePercent,
	string FontFamily,
	ReaderTheme Theme,
	bool UsePagedLayout = true,
	string? AdditionalCss = null)
{
	public static EpubReaderSettings Default { get; } = new(100, "Georgia, serif", ReaderTheme.KindleLight);

	public EpubReaderSettings WithFontSizePercent(double fontSizePercent)
	{
		var clamped = Math.Clamp(fontSizePercent, 75, 250);
		return this with { FontSizePercent = clamped };
	}
}