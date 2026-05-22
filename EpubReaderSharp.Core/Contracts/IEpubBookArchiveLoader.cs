namespace EpubReaderSharp;

public interface IEpubBookArchiveLoader
{
	Task<EpubBook> LoadAsync(Stream archiveStream, CancellationToken cancellationToken = default);
}
