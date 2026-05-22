namespace EpubReaderSharp;

public static class ReaderCssVariableMapBuilder
{
	public static IReadOnlyDictionary<string, string> Build(EpubReaderSettings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		return new Dictionary<string, string>
		{
			["--USER__fontSize"] = $"{settings.FontSizePercent}%",
			["--USER__fontFamily"] = settings.FontFamily,
			["--USER__backgroundColor"] = settings.Theme.BackgroundColor,
			["--USER__textColor"] = settings.Theme.TextColor,
			["--USER__linkColor"] = settings.Theme.LinkColor,
			["--USER__visitedColor"] = settings.Theme.VisitedColor,
			["--USER__selectionBackgroundColor"] = settings.Theme.SelectionBackgroundColor,
			["--USER__selectionTextColor"] = settings.Theme.SelectionTextColor,
			["--USER__view"] = settings.UsePagedLayout ? "readium-paged-on" : "readium-scroll-on"
		};
	}
}