using EpubReaderSharp;

namespace EpubReaderSharp.DeviceTests;

public class WindowsPresentationModeTests
{
	[Fact]
	public void Windows_defaults_to_full_page_layout()
	{
		var mode = ReaderPresentationAdvisor.GetPreferredMode(ReaderTargetPlatform.Windows);

		Assert.Equal(ReaderPresentationMode.FullPage, mode);
	}

	[Fact]
	public void MacCatalyst_defaults_to_full_page_layout()
	{
		var mode = ReaderPresentationAdvisor.GetPreferredMode(ReaderTargetPlatform.MacCatalyst);

		Assert.Equal(ReaderPresentationMode.FullPage, mode);
	}
}