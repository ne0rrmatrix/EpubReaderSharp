using System.Diagnostics;
using System.Text.RegularExpressions;

namespace EpubReaderSharp;

static class PaginationMetricsParser
{
	static readonly PaginationMetrics defaultMetrics = new(1, 0);
	static readonly Regex pageCountRegex = new(@"""?pageCount""?\s*:\s*(?<value>-?\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
	static readonly Regex currentPageIndexRegex = new(@"""?currentPageIndex""?\s*:\s*(?<value>-?\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	public static PaginationMetrics Parse(string? pageMetricsJson)
	{
		if (string.IsNullOrWhiteSpace(pageMetricsJson))
		{
			return defaultMetrics;
		}

		var candidate = pageMetricsJson.Trim();
		for (var attempt = 0; attempt < 4; attempt++)
		{
			if (TryParseMetrics(candidate, out var metrics))
			{
				return metrics;
			}

			if (TryDecodeJsonString(candidate, out var decodedCandidate))
			{
				candidate = decodedCandidate.Trim();
				continue;
			}

			if (TryUnescapeCandidate(candidate, out var unescapedCandidate))
			{
				candidate = unescapedCandidate.Trim();
				continue;
			}

			break;
		}

		Debug.WriteLine($"Unable to parse pagination metrics payload: {pageMetricsJson}");
		return defaultMetrics;
	}

	static bool TryParseMetrics(string candidate, out PaginationMetrics metrics)
	{
		var pageCountMatch = pageCountRegex.Match(candidate);
		var currentPageIndexMatch = currentPageIndexRegex.Match(candidate);
		if (pageCountMatch.Success
			&& currentPageIndexMatch.Success
			&& int.TryParse(pageCountMatch.Groups["value"].Value, out var pageCount)
			&& int.TryParse(currentPageIndexMatch.Groups["value"].Value, out var currentPageIndex))
		{
			metrics = new PaginationMetrics(Math.Max(1, pageCount), Math.Max(0, currentPageIndex));
			return true;
		}

		metrics = defaultMetrics;
		return false;
	}

	static bool TryDecodeJsonString(string candidate, out string decodedCandidate)
	{
		if (candidate.Length < 2 || candidate[0] != '"' || candidate[^1] != '"')
		{
			decodedCandidate = candidate;
			return false;
		}

		decodedCandidate = candidate[1..^1]
			.Replace("\\\"", "\"", StringComparison.Ordinal)
			.Replace("\\\\", "\\", StringComparison.Ordinal)
			.Replace("\\/", "/", StringComparison.Ordinal)
			.Replace("\\b", "\b", StringComparison.Ordinal)
			.Replace("\\f", "\f", StringComparison.Ordinal)
			.Replace("\\n", "\n", StringComparison.Ordinal)
			.Replace("\\r", "\r", StringComparison.Ordinal)
			.Replace("\\t", "\t", StringComparison.Ordinal);
		return !string.Equals(decodedCandidate, candidate, StringComparison.Ordinal);
	}

	static bool TryUnescapeCandidate(string candidate, out string unescapedCandidate)
	{
		if (!candidate.Contains('\\', StringComparison.Ordinal))
		{
			unescapedCandidate = candidate;
			return false;
		}

		unescapedCandidate = Regex.Unescape(candidate);
		return !string.Equals(unescapedCandidate, candidate, StringComparison.Ordinal);
	}
}

sealed record PaginationMetrics(int PageCount, int CurrentPageIndex);