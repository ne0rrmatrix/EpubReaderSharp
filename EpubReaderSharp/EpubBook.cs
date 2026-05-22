namespace EpubReaderSharp;

public sealed class EpubBook
{
	public EpubBook(
		string id,
		string title,
		string author,
		IReadOnlyList<EpubSection> sections,
		IReadOnlyList<EpubTocEntry>? tableOfContents = null)
	{
		if (string.IsNullOrWhiteSpace(id))
		{
			throw new ArgumentException("Book id is required.", nameof(id));
		}

		if (string.IsNullOrWhiteSpace(title))
		{
			throw new ArgumentException("Book title is required.", nameof(title));
		}

		if (sections is null || sections.Count == 0)
		{
			throw new ArgumentException("A book must contain at least one section.", nameof(sections));
		}

		Id = id;
		Title = title;
		Author = string.IsNullOrWhiteSpace(author) ? "Unknown author" : author;
		Sections = sections;
		TableOfContents = tableOfContents ?? [];
	}

	public string Id { get; }

	public string Title { get; }

	public string Author { get; }

	public IReadOnlyList<EpubSection> Sections { get; }

	public IReadOnlyList<EpubTocEntry> TableOfContents { get; }
}