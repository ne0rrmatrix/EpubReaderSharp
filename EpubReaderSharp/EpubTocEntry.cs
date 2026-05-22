namespace EpubReaderSharp;

public sealed class EpubTocEntry
{
	public EpubTocEntry(
		string id,
		string title,
		string sectionId,
		string? fragmentId = null,
		IReadOnlyList<EpubTocEntry>? children = null)
	{
		if (string.IsNullOrWhiteSpace(id))
		{
			throw new ArgumentException("TOC id is required.", nameof(id));
		}

		if (string.IsNullOrWhiteSpace(title))
		{
			throw new ArgumentException("TOC title is required.", nameof(title));
		}

		if (string.IsNullOrWhiteSpace(sectionId))
		{
			throw new ArgumentException("TOC section id is required.", nameof(sectionId));
		}

		Id = id;
		Title = title;
		SectionId = sectionId;
		FragmentId = fragmentId;
		Children = children ?? [];
	}

	public string Id { get; }

	public string Title { get; }

	public string SectionId { get; }

	public string? FragmentId { get; }

	public IReadOnlyList<EpubTocEntry> Children { get; }
}