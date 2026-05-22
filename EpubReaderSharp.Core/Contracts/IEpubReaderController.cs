namespace EpubReaderSharp;

public interface IEpubReaderController
{
	event EventHandler<EpubReaderLocation>? LocationChanged;

	event EventHandler<EpubBook>? BookOpened;

	event EventHandler<EpubReaderSettings>? SettingsApplied;

	EpubReaderSettings Settings { get; }

	IReadOnlyList<EpubTocEntry> GetFlattenedTableOfContents();

	Task<EpubReaderRenderState> OpenBookAsync(EpubBook book, CancellationToken cancellationToken = default);

	Task<EpubReaderRenderState> ApplySettingsAsync(EpubReaderSettings settings, CancellationToken cancellationToken = default);

	Task<EpubReaderRenderState?> UpdateViewportAsync(EpubViewportMetrics viewport, CancellationToken cancellationToken = default);

	Task<EpubReaderRenderState?> UpdatePaginationMeasurementAsync(EpubPaginationMeasurement measurement, CancellationToken cancellationToken = default);

	Task<EpubReaderRenderState> GoToNextPageAsync(CancellationToken cancellationToken = default);

	Task<EpubReaderRenderState> GoToPreviousPageAsync(CancellationToken cancellationToken = default);

	Task<EpubReaderRenderState> GoToTocEntryAsync(string tocEntryId, CancellationToken cancellationToken = default);

	Task<EpubReaderLocation> GetCurrentLocationAsync(CancellationToken cancellationToken = default);
}