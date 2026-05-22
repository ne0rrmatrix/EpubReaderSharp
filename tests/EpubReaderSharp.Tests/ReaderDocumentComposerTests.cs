using EpubReaderSharp;

namespace EpubReaderSharp.Tests;

public class ReaderDocumentComposerTests
{
	[Fact]
	public void Compose_includes_paged_layout_width_compensation_for_inline_padding()
	{
		var book = new EpubBook(
			"book-1",
			"Demo",
			"Author",
			[
				new EpubSection("section-1", "Section 1", "<p>Content</p>")
			]);

		var html = ReaderDocumentComposer.Compose(book, book.Sections[0], EpubReaderSettings.Default);

		Assert.Contains("const viewportOverride = { width: 0, height: 0 };", html, StringComparison.Ordinal);
		Assert.Contains("setViewport: function (width, height)", html, StringComparison.Ordinal);
		Assert.Contains("flow.style.width = `${viewportWidth}px`", html, StringComparison.Ordinal);
		Assert.Contains("flow.style.columnWidth = `${viewportWidth}px`", html, StringComparison.Ordinal);
		Assert.Contains("flow.style.columnGap = '0px'", html, StringComparison.Ordinal);
	}
}
