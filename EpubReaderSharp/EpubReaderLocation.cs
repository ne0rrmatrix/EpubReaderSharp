namespace EpubReaderSharp;

public sealed record EpubReaderLocation(
	string BookId,
	string SectionId,
	string SectionTitle,
	int SectionIndex,
	int SectionCount,
	int LogicalPageNumber,
	int LogicalPageCount,
	string? TocEntryTitle = null,
	int SectionPageNumber = 1,
	int SectionPageCount = 1)
{
	public double Progress => SectionCount == 0 ? 0 : (double)LogicalPageNumber / LogicalPageCount;
}