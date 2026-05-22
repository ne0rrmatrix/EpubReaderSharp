namespace EpubReaderSharp;

public sealed class EpubSection
{
	public EpubSection(string id, string title, string htmlContent)
	{
		if (string.IsNullOrWhiteSpace(id))
		{
			throw new ArgumentException("Section id is required.", nameof(id));
		}

		if (string.IsNullOrWhiteSpace(title))
		{
			throw new ArgumentException("Section title is required.", nameof(title));
		}

		if (string.IsNullOrWhiteSpace(htmlContent))
		{
			throw new ArgumentException("Section html content is required.", nameof(htmlContent));
		}

		Id = id;
		Title = title;
		HtmlContent = htmlContent;
	}

	public string Id { get; }

	public string Title { get; }

	public string HtmlContent { get; }
}