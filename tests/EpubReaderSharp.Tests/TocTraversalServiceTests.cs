using EpubReaderSharp;

namespace EpubReaderSharp.Tests;

public class TocTraversalServiceTests
{
	[Fact]
	public void Flatten_returns_parent_entries_before_nested_children()
	{
		var toc = new List<EpubTocEntry>
		{
			new(
				"chapter-1",
				"Chapter One",
				"chapter-one",
				children:
				[
					new EpubTocEntry("chapter-1.1", "Scene One", "chapter-one")
				])
		};

		var flattened = TocTraversalService.Flatten(toc);

		Assert.Collection(
			flattened,
			entry => Assert.Equal("chapter-1", entry.Id),
			entry => Assert.Equal("chapter-1.1", entry.Id));
	}
}