using EpubReaderSharp;

namespace EpubReaderSharp.Tests;

public class EpubReaderControllerTests
{
	[Fact]
	public void GetFlattenedTableOfContents_returns_empty_before_book_is_open()
	{
		var controller = CreateController();

		var toc = controller.GetFlattenedTableOfContents();

		Assert.Empty(toc);
	}

	[Fact]
	public async Task OpenBookAsync_starts_on_first_section()
	{
		var controller = CreateController();
		var renderState = await controller.OpenBookAsync(CreateBook());

		Assert.Equal("intro", renderState.Location.SectionId);
		Assert.Equal(1, renderState.Location.LogicalPageNumber);
		Assert.True(renderState.CanGoNext);
		Assert.False(renderState.CanGoPrevious);
	}

	[Fact]
	public async Task GoToNextPageAsync_stops_at_last_section()
	{
		var controller = CreateController();
		await controller.OpenBookAsync(CreateBook());

		await controller.GoToNextPageAsync();
		var renderState = await controller.GoToNextPageAsync();

		Assert.Equal("chapter-one", renderState.Location.SectionId);
		Assert.False(renderState.CanGoNext);
		Assert.True(renderState.CanGoPrevious);
	}

	[Fact]
	public async Task GoToPreviousPageAsync_stops_at_first_section()
	{
		var controller = CreateController();
		await controller.OpenBookAsync(CreateBook());
		await controller.GoToNextPageAsync();

		var renderState = await controller.GoToPreviousPageAsync();

		Assert.Equal("intro", renderState.Location.SectionId);
		Assert.False(renderState.CanGoPrevious);
	}

	[Fact]
	public async Task GoToTocEntryAsync_navigates_to_matching_section()
	{
		var controller = CreateController();
		await controller.OpenBookAsync(CreateBook());

		var renderState = await controller.GoToTocEntryAsync("chapter-1");

		Assert.Equal("Chapter One", renderState.Location.TocEntryTitle);
		Assert.Equal("chapter-one", renderState.Location.SectionId);
		Assert.Equal(2, renderState.Location.LogicalPageNumber);
	}

	[Fact]
	public async Task GoToTocEntryAsync_preserves_fragment_target_for_dom_navigation()
	{
		var controller = CreateController();
		await controller.OpenBookAsync(CreateBookWithFragmentToc());

		var renderState = await controller.GoToTocEntryAsync("chapter-1-part-a");

		Assert.Equal("part-a", renderState.TargetFragmentId);
		Assert.Equal("chapter-one", renderState.Location.SectionId);
	}

	[Fact]
	public async Task UpdatePaginationMeasurementAsync_clears_pending_fragment_after_measurement_is_applied()
	{
		var controller = CreateController();
		await controller.OpenBookAsync(CreateBookWithFragmentToc());
		await controller.GoToTocEntryAsync("chapter-1-part-a");

		var renderState = await controller.UpdatePaginationMeasurementAsync(new EpubPaginationMeasurement("chapter-one", 4, 2));

		Assert.NotNull(renderState);
		Assert.Null(renderState.TargetFragmentId);
		Assert.Equal(3, renderState.Location.SectionPageNumber);
		Assert.Equal(3, renderState.Location.LogicalPageNumber);
	}

	[Fact]
	public async Task GoToTocEntryAsync_throws_for_unknown_entry()
	{
		var controller = CreateController();
		await controller.OpenBookAsync(CreateBook());

		var act = async () => await controller.GoToTocEntryAsync("missing");

		var exception = await Assert.ThrowsAsync<InvalidOperationException>(act);
		Assert.Contains("No TOC entry", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task ApplySettingsAsync_updates_rendered_document_with_readium_variables()
	{
		var controller = CreateController();
		await controller.OpenBookAsync(CreateBook());
		var settings = EpubReaderSettings.Default with { Theme = ReaderTheme.Night, FontFamily = "Bookerly, serif", FontSizePercent = 130 };

		var renderState = await controller.ApplySettingsAsync(settings);

		Assert.Contains("--USER__fontSize: 130%", renderState.Html, StringComparison.Ordinal);
		Assert.Contains("--USER__fontFamily: Bookerly, serif", renderState.Html, StringComparison.Ordinal);
		Assert.Contains("--USER__backgroundColor: #111315", renderState.Html, StringComparison.Ordinal);
		Assert.Equal(settings, controller.Settings);
	}

	[Fact]
	public async Task GetCurrentLocationAsync_throws_before_opening_a_book()
	{
		var controller = CreateController();

		var act = async () => await controller.GetCurrentLocationAsync();

		var exception = await Assert.ThrowsAsync<InvalidOperationException>(act);
		Assert.Contains("Open a book", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GoToNextPageAsync_moves_within_same_section_when_pagination_creates_multiple_pages()
	{
		var controller = CreateController();
		await controller.OpenBookAsync(CreatePaginatedBook());
		await controller.ApplySettingsAsync(EpubReaderSettings.Default with { FontSizePercent = 250, UsePagedLayout = true });

		var renderState = await controller.GoToNextPageAsync();

		Assert.Equal("chapter-one", renderState.Location.SectionId);
		Assert.Equal(2, renderState.Location.LogicalPageNumber);
		Assert.True(renderState.Location.LogicalPageCount > 2);
		Assert.True(renderState.CanGoPrevious);
		Assert.True(renderState.CanGoNext);
	}

	[Fact]
	public async Task ApplySettingsAsync_with_scrolled_layout_reverts_to_section_based_page_count()
	{
		var controller = CreateController();
		await controller.OpenBookAsync(CreatePaginatedBook());
		await controller.ApplySettingsAsync(EpubReaderSettings.Default with { FontSizePercent = 250, UsePagedLayout = true });

		var renderState = await controller.ApplySettingsAsync(EpubReaderSettings.Default with { UsePagedLayout = false });

		Assert.Equal(1, renderState.Location.LogicalPageNumber);
		Assert.Equal(2, renderState.Location.LogicalPageCount);
		Assert.Equal("chapter-one", renderState.Location.SectionId);
	}

	[Fact]
	public async Task UpdateViewportAsync_with_narrower_viewport_increases_total_page_count()
	{
		var controller = CreateController();
		await controller.OpenBookAsync(CreatePaginatedBook());
		await controller.ApplySettingsAsync(EpubReaderSettings.Default with { FontSizePercent = 120, UsePagedLayout = true });

		var wideRenderState = await controller.UpdateViewportAsync(new EpubViewportMetrics(1200, 900));
		var narrowRenderState = await controller.UpdateViewportAsync(new EpubViewportMetrics(360, 640));

		Assert.NotNull(wideRenderState);
		Assert.NotNull(narrowRenderState);
		Assert.True(narrowRenderState.Location.LogicalPageCount > wideRenderState.Location.LogicalPageCount);
	}

	[Fact]
	public async Task UpdateViewportAsync_preserves_relative_position_within_section_after_repagination()
	{
		var controller = CreateController();
		await controller.OpenBookAsync(CreatePaginatedBook());
		await controller.ApplySettingsAsync(EpubReaderSettings.Default with { FontSizePercent = 150, UsePagedLayout = true });
		await controller.UpdateViewportAsync(new EpubViewportMetrics(420, 720));
		await controller.GoToNextPageAsync();
		await controller.GoToNextPageAsync();

		var renderState = await controller.UpdateViewportAsync(new EpubViewportMetrics(900, 720));

		Assert.NotNull(renderState);
		Assert.Equal("chapter-one", renderState.Location.SectionId);
		Assert.True(renderState.Location.LogicalPageNumber >= 1);
		Assert.True(renderState.Location.LogicalPageNumber <= renderState.Location.LogicalPageCount);
	}

	static EpubReaderController CreateController()
	{
		return new EpubReaderController();
	}

	static EpubBook CreateBook()
	{
		return new EpubBook(
			"book-1",
			"Demo",
			"Author",
			[
				new EpubSection("intro", "Introduction", "<p>Intro</p>"),
				new EpubSection("chapter-one", "Chapter One", "<p>One</p>")
			],
			[
				new EpubTocEntry("intro", "Introduction", "intro"),
				new EpubTocEntry("chapter-1", "Chapter One", "chapter-one")
			]);
	}

	static EpubBook CreatePaginatedBook()
	{
		var longParagraph = string.Join(' ', Enumerable.Repeat("Pagination should move within a section before the controller advances to the next chapter.", 60));
		return new EpubBook(
			"book-2",
			"Paginated Demo",
			"Author",
			[
				new EpubSection("chapter-one", "Chapter One", $"<p>{longParagraph}</p><p>{longParagraph}</p><p>{longParagraph}</p>"),
				new EpubSection("chapter-two", "Chapter Two", "<p>Short ending.</p>")
			],
			[
				new EpubTocEntry("chapter-1", "Chapter One", "chapter-one"),
				new EpubTocEntry("chapter-2", "Chapter Two", "chapter-two")
			]);
	}

	static EpubBook CreateBookWithFragmentToc()
	{
		return new EpubBook(
			"book-3",
			"Fragment Demo",
			"Author",
			[
				new EpubSection("chapter-one", "Chapter One", "<p>Intro</p><p id=\"part-a\">Target paragraph.</p><p>Tail.</p>"),
				new EpubSection("chapter-two", "Chapter Two", "<p>Next chapter.</p>")
			],
			[
				new EpubTocEntry("chapter-1", "Chapter One", "chapter-one"),
				new EpubTocEntry("chapter-1-part-a", "Part A", "chapter-one", "part-a"),
				new EpubTocEntry("chapter-2", "Chapter Two", "chapter-two")
			]);
	}
}