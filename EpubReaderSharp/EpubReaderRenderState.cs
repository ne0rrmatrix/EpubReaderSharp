namespace EpubReaderSharp;

public sealed record EpubReaderRenderState(
	string Html,
	EpubReaderLocation Location,
	bool CanGoPrevious,
	bool CanGoNext,
	ReaderPresentationMode PresentationMode,
	string? TargetFragmentId = null);