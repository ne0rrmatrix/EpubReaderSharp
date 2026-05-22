namespace EpubReaderSharp;

public static class ReaderPresentationAdvisor
{
	public static ReaderPresentationMode GetPreferredMode(ReaderTargetPlatform platform)
	{
		return platform is ReaderTargetPlatform.Android or ReaderTargetPlatform.iOS
			? ReaderPresentationMode.FullScreen
			: ReaderPresentationMode.FullPage;
	}
}