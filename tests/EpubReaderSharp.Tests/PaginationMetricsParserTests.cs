using EpubReaderSharp;

namespace EpubReaderSharp.Tests;

public class PaginationMetricsParserTests
{
	[Fact]
	public void Parse_returns_metrics_for_plain_json_object()
	{
		var metrics = PaginationMetricsParser.Parse("{" + "\"pageCount\":4,\"currentPageIndex\":2}");

		Assert.Equal(4, metrics.PageCount);
		Assert.Equal(2, metrics.CurrentPageIndex);
	}

	[Fact]
	public void Parse_returns_metrics_for_json_string_payload()
	{
		var metrics = PaginationMetricsParser.Parse("\"{\\\"pageCount\\\":5,\\\"currentPageIndex\\\":3}\"");

		Assert.Equal(5, metrics.PageCount);
		Assert.Equal(3, metrics.CurrentPageIndex);
	}

	[Fact]
	public void Parse_returns_metrics_for_object_with_escaped_property_quotes()
	{
		var metrics = PaginationMetricsParser.Parse("{\\\"pageCount\\\":6,\\\"currentPageIndex\\\":4}");

		Assert.Equal(6, metrics.PageCount);
		Assert.Equal(4, metrics.CurrentPageIndex);
	}

	[Fact]
	public void Parse_returns_default_metrics_for_invalid_payload()
	{
		var metrics = PaginationMetricsParser.Parse("not-json");

		Assert.Equal(1, metrics.PageCount);
		Assert.Equal(0, metrics.CurrentPageIndex);
	}
}