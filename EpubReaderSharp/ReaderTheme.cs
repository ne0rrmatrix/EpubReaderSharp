namespace EpubReaderSharp;

public sealed record ReaderTheme(
	string Name,
	string BackgroundColor,
	string TextColor,
	string LinkColor,
	string VisitedColor,
	string SelectionBackgroundColor,
	string SelectionTextColor)
{
	public static ReaderTheme KindleLight { get; } = new(
		"KindleLight",
		"#F6F1E4",
		"#1E1C18",
		"#5A3E2B",
		"#6A4B34",
		"#B89B72",
		"#1E1C18");

	public static ReaderTheme Sepia { get; } = new(
		"Sepia",
		"#FBF0D9",
		"#34281F",
		"#704E2E",
		"#8B6A4E",
		"#D9BC91",
		"#34281F");

	public static ReaderTheme Night { get; } = new(
		"Night",
		"#111315",
		"#F3EFE6",
		"#B5C7FF",
		"#9FAFD6",
		"#465470",
		"#F3EFE6");
}