namespace EpubReaderSharp;

public static class TocTraversalService
{
	public static IReadOnlyList<EpubTocEntry> Flatten(IReadOnlyList<EpubTocEntry> entries)
	{
		ArgumentNullException.ThrowIfNull(entries);

		var flattened = new List<EpubTocEntry>();
		foreach (var entry in entries)
		{
			FlattenInto(entry, flattened);
		}

		return flattened;
	}

	static void FlattenInto(EpubTocEntry entry, ICollection<EpubTocEntry> flattened)
	{
		flattened.Add(entry);
		foreach (var child in entry.Children)
		{
			FlattenInto(child, flattened);
		}
	}
}