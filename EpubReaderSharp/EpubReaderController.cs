namespace EpubReaderSharp;

public sealed class EpubReaderController : IEpubReaderController
{
	EpubBook? currentBook;
	EpubViewportMetrics? viewportMetrics;
	IReadOnlyDictionary<string, int> estimatedSectionPageCounts = new Dictionary<string, int>(StringComparer.Ordinal);
	Dictionary<string, int> measuredSectionPageCounts = new(StringComparer.Ordinal);
	EpubReaderSettings settings = EpubReaderSettings.Default;
	int currentSectionIndex;
	int currentSectionPageIndex;
	string? pendingFragmentId;

	public event EventHandler<EpubReaderLocation>? LocationChanged;

	public event EventHandler<EpubBook>? BookOpened;

	public event EventHandler<EpubReaderSettings>? SettingsApplied;

	public EpubReaderSettings Settings => settings;

	public IReadOnlyList<EpubTocEntry> GetFlattenedTableOfContents()
	{
		return currentBook is null
			? []
			: TocTraversalService.Flatten(currentBook.TableOfContents);
	}

	public Task<EpubReaderRenderState> OpenBookAsync(EpubBook book, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(book);
		cancellationToken.ThrowIfCancellationRequested();

		currentBook = book;
		currentSectionIndex = 0;
		currentSectionPageIndex = 0;
		pendingFragmentId = null;
		measuredSectionPageCounts = new Dictionary<string, int>(StringComparer.Ordinal);
		RecalculateEstimatedPageCounts();
		var renderState = BuildRenderState();
		BookOpened?.Invoke(this, book);
		LocationChanged?.Invoke(this, renderState.Location);
		return Task.FromResult(renderState);
	}

	public Task<EpubReaderRenderState> ApplySettingsAsync(EpubReaderSettings settings, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(settings);
		EnsureBookIsOpen();
		cancellationToken.ThrowIfCancellationRequested();

		var currentSectionId = currentBook!.Sections[currentSectionIndex].Id;
		var currentSectionProgress = GetCurrentSectionProgress();
		this.settings = settings;
		pendingFragmentId = null;
		measuredSectionPageCounts = new Dictionary<string, int>(StringComparer.Ordinal);
		RecalculateEstimatedPageCounts();
		ResolvePosition(currentSectionId, currentSectionProgress);
		var renderState = BuildRenderState();
		SettingsApplied?.Invoke(this, this.settings);
		LocationChanged?.Invoke(this, renderState.Location);
		return Task.FromResult(renderState);
	}

	public Task<EpubReaderRenderState?> UpdateViewportAsync(EpubViewportMetrics viewport, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(viewport);
		cancellationToken.ThrowIfCancellationRequested();

		if (!viewport.HasArea)
		{
			return Task.FromResult<EpubReaderRenderState?>(null);
		}

		var currentSectionId = currentBook?.Sections[currentSectionIndex].Id;
		var currentSectionProgress = currentBook is null ? 0 : GetCurrentSectionProgress();
		viewportMetrics = viewport;
		if (currentBook is null)
		{
			return Task.FromResult<EpubReaderRenderState?>(null);
		}

		pendingFragmentId = null;
		measuredSectionPageCounts = new Dictionary<string, int>(StringComparer.Ordinal);
		RecalculateEstimatedPageCounts();
		ResolvePosition(currentSectionId ?? currentBook.Sections[0].Id, currentSectionProgress);
		var renderState = BuildRenderState();
		LocationChanged?.Invoke(this, renderState.Location);
		return Task.FromResult<EpubReaderRenderState?>(renderState);
	}

	public Task<EpubReaderRenderState?> UpdatePaginationMeasurementAsync(EpubPaginationMeasurement measurement, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(measurement);
		EnsureBookIsOpen();
		cancellationToken.ThrowIfCancellationRequested();

		if (measurement.Viewport?.HasArea ?? false)
		{
			viewportMetrics = measurement.Viewport;
		}

		var sectionIndex = FindSectionIndex(measurement.SectionId);
		measuredSectionPageCounts[measurement.SectionId] = Math.Max(1, measurement.PageCount);
		if (sectionIndex == currentSectionIndex)
		{
			currentSectionPageIndex = Math.Clamp(measurement.CurrentPageIndex, 0, GetSectionPageCount(currentSectionIndex) - 1);
			pendingFragmentId = null;
		}

		var renderState = BuildRenderState();
		LocationChanged?.Invoke(this, renderState.Location);
		return Task.FromResult<EpubReaderRenderState?>(renderState);
	}

	public Task<EpubReaderRenderState> GoToNextPageAsync(CancellationToken cancellationToken = default)
	{
		EnsureBookIsOpen();
		cancellationToken.ThrowIfCancellationRequested();
		var currentSectionPageCount = GetSectionPageCount(currentSectionIndex);
		if (currentSectionPageIndex < currentSectionPageCount - 1)
		{
			currentSectionPageIndex++;
			pendingFragmentId = null;
		}
		else if (currentSectionIndex < currentBook!.Sections.Count - 1)
		{
			currentSectionIndex++;
			currentSectionPageIndex = 0;
			pendingFragmentId = null;
		}

		var renderState = BuildRenderState();
		LocationChanged?.Invoke(this, renderState.Location);
		return Task.FromResult(renderState);
	}

	public Task<EpubReaderRenderState> GoToPreviousPageAsync(CancellationToken cancellationToken = default)
	{
		EnsureBookIsOpen();
		cancellationToken.ThrowIfCancellationRequested();
		if (currentSectionPageIndex > 0)
		{
			currentSectionPageIndex--;
			pendingFragmentId = null;
		}
		else if (currentSectionIndex > 0)
		{
			currentSectionIndex--;
			currentSectionPageIndex = GetSectionPageCount(currentSectionIndex) - 1;
			pendingFragmentId = null;
		}

		var renderState = BuildRenderState();
		LocationChanged?.Invoke(this, renderState.Location);
		return Task.FromResult(renderState);
	}

	public Task<EpubReaderRenderState> GoToTocEntryAsync(string tocEntryId, CancellationToken cancellationToken = default)
	{
		EnsureBookIsOpen();
		cancellationToken.ThrowIfCancellationRequested();

		var tocEntry = GetFlattenedTableOfContents().FirstOrDefault(entry => entry.Id.Equals(tocEntryId, StringComparison.Ordinal));
		if (tocEntry is null)
		{
			throw new InvalidOperationException($"No TOC entry with id '{tocEntryId}' exists in the current book.");
		}

		currentSectionIndex = FindSectionIndex(tocEntry.SectionId);
		currentSectionPageIndex = 0;
		pendingFragmentId = tocEntry.FragmentId;
		var renderState = BuildRenderState(tocEntry.Title);
		LocationChanged?.Invoke(this, renderState.Location);
		return Task.FromResult(renderState);
	}

	public Task<EpubReaderLocation> GetCurrentLocationAsync(CancellationToken cancellationToken = default)
	{
		EnsureBookIsOpen();
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult(BuildRenderState().Location);
	}

	EpubReaderRenderState BuildRenderState(string? tocEntryTitle = null)
	{
		EnsureBookIsOpen();
		var section = currentBook!.Sections[currentSectionIndex];
		var html = ReaderDocumentComposer.Compose(currentBook!, section, settings);
		var sectionPageCount = GetSectionPageCount(currentSectionIndex);
		var sectionPageNumber = Math.Clamp(currentSectionPageIndex + 1, 1, sectionPageCount);
		var location = new EpubReaderLocation(
			currentBook!.Id,
			section.Id,
			section.Title,
			currentSectionIndex,
			currentBook.Sections.Count,
			GetLogicalPageNumber(currentSectionIndex, sectionPageNumber),
			GetLogicalPageCount(),
			tocEntryTitle,
			sectionPageNumber,
			sectionPageCount);

		return new EpubReaderRenderState(
			html,
			location,
			currentSectionIndex > 0 || currentSectionPageIndex > 0,
			currentSectionIndex < currentBook.Sections.Count - 1 || currentSectionPageIndex < sectionPageCount - 1,
			GetPresentationMode(),
			pendingFragmentId);
	}

	int FindSectionIndex(string sectionId)
	{
		for (var index = 0; index < currentBook!.Sections.Count; index++)
		{
			if (currentBook.Sections[index].Id.Equals(sectionId, StringComparison.Ordinal))
			{
				return index;
			}
		}

		throw new InvalidOperationException($"No section with id '{sectionId}' exists in the current book.");
	}

	double GetCurrentSectionProgress()
	{
		var currentSectionPageCount = GetSectionPageCount(currentSectionIndex);
		return currentSectionPageCount <= 1
			? 0
			: (double)currentSectionPageIndex / (currentSectionPageCount - 1);
	}

	void ResolvePosition(string sectionId, double sectionProgress)
	{
		currentSectionIndex = FindSectionIndex(sectionId);
		var pagesInSection = GetSectionPageCount(currentSectionIndex);
		var clampedProgress = Math.Clamp(sectionProgress, 0, 1);
		currentSectionPageIndex = pagesInSection <= 1
			? 0
			: (int)Math.Round(clampedProgress * (pagesInSection - 1), MidpointRounding.AwayFromZero);
	}

	int GetSectionPageCount(int sectionIndex)
	{
		var sectionId = currentBook!.Sections[sectionIndex].Id;
		if (measuredSectionPageCounts.TryGetValue(sectionId, out var measuredPageCount))
		{
			return Math.Max(1, measuredPageCount);
		}

		return estimatedSectionPageCounts.TryGetValue(sectionId, out var estimatedPageCount)
			? Math.Max(1, estimatedPageCount)
			: 1;
	}

	int GetLogicalPageNumber(int sectionIndex, int sectionPageNumber)
	{
		var total = 0;
		for (var index = 0; index < sectionIndex; index++)
		{
			total += GetSectionPageCount(index);
		}

		return total + sectionPageNumber;
	}

	int GetLogicalPageCount()
	{
		var total = 0;
		for (var index = 0; index < currentBook!.Sections.Count; index++)
		{
			total += GetSectionPageCount(index);
		}

		return Math.Max(1, total);
	}

	void RecalculateEstimatedPageCounts()
	{
		estimatedSectionPageCounts = EpubPaginationService.EstimateSectionPageCounts(currentBook!, settings, viewportMetrics);
	}

	static ReaderPresentationMode GetPresentationMode()
	{
#if ANDROID
		return ReaderPresentationAdvisor.GetPreferredMode(ReaderTargetPlatform.Android);
#elif IOS
		return ReaderPresentationAdvisor.GetPreferredMode(ReaderTargetPlatform.iOS);
#elif MACCATALYST
		return ReaderPresentationAdvisor.GetPreferredMode(ReaderTargetPlatform.MacCatalyst);
#else
		return ReaderPresentationAdvisor.GetPreferredMode(ReaderTargetPlatform.Windows);
#endif
	}

	void EnsureBookIsOpen()
	{
		if (currentBook is null)
		{
			throw new InvalidOperationException("Open a book before using the reader controller.");
		}

		if (estimatedSectionPageCounts.Count == 0)
		{
			RecalculateEstimatedPageCounts();
		}
	}
}