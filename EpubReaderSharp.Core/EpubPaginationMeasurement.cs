namespace EpubReaderSharp;

public sealed record EpubPaginationMeasurement(
	string SectionId,
	int PageCount,
	int CurrentPageIndex,
	EpubViewportMetrics? Viewport = null);