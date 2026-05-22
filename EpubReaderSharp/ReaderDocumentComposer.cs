using System.Globalization;
using System.Net;
using System.Text;

namespace EpubReaderSharp;

public static class ReaderDocumentComposer
{
	const string paginationScript = """
(function () {
	const viewportOverride = { width: 0, height: 0 };
	const getViewportWidth = () => Math.max(viewportOverride.width || 0, window.innerWidth || 0, document.documentElement.clientWidth || 0, 1);
	const getViewportHeight = () => Math.max(viewportOverride.height || 0, window.innerHeight || 0, document.documentElement.clientHeight || 0, 1);
	const getScroller = () => document.scrollingElement || document.documentElement || document.body;
	const getFlow = () => document.getElementById('reader-flow');
	const findAnchor = (fragmentId) => {
		if (!fragmentId) {
			return null;
		}

		return document.getElementById(fragmentId)
			|| document.querySelector(`[name="${CSS.escape(fragmentId)}"]`)
			|| document.querySelector(`a[href="#${CSS.escape(fragmentId)}"]`);
	};
	const updateLayout = () => {
		const flow = getFlow();
		if (!flow) {
			return { pageCount: 1, currentPageIndex: 0 };
		}

		const isPaged = getComputedStyle(document.documentElement).getPropertyValue('--USER__view').trim() === 'readium-paged-on';
		document.body.classList.toggle('reader-paged', isPaged);
		const scroller = getScroller();
		if (!isPaged) {
			scroller.scrollTo({ left: 0, top: 0, behavior: 'instant' });
			return { pageCount: 1, currentPageIndex: 0 };
		}

		const viewportWidth = getViewportWidth();
		const viewportHeight = getViewportHeight();
		flow.style.width = `${viewportWidth}px`;
		flow.style.minHeight = `${viewportHeight}px`;
		flow.style.columnWidth = `${viewportWidth}px`;
		flow.style.columnGap = '0px';
		flow.style.columnFill = 'auto';
		const pageCount = Math.max(1, Math.ceil(flow.scrollWidth / viewportWidth));
		const currentPageIndex = Math.max(0, Math.min(pageCount - 1, Math.round((scroller.scrollLeft || window.scrollX || 0) / viewportWidth)));
		return { pageCount, currentPageIndex };
	};

	window.__epubReader = {
		setViewport: function (width, height) {
			viewportOverride.width = Math.max(0, Number(width) || 0);
			viewportOverride.height = Math.max(0, Number(height) || 0);
			return JSON.stringify({ width: getViewportWidth(), height: getViewportHeight() });
		},
		refreshPagination: function () {
			return JSON.stringify(updateLayout());
		},
		goToPage: function (pageIndex) {
			const metrics = updateLayout();
			const scroller = getScroller();
			const viewportWidth = getViewportWidth();
			const clampedPageIndex = Math.max(0, Math.min(metrics.pageCount - 1, Number(pageIndex) || 0));
			scroller.scrollTo({ left: clampedPageIndex * viewportWidth, top: 0, behavior: 'instant' });
			return JSON.stringify({ pageCount: metrics.pageCount, currentPageIndex: clampedPageIndex });
		},
		goToFragment: function (fragmentId, fallbackPageIndex) {
			const metrics = updateLayout();
			const scroller = getScroller();
			const viewportWidth = getViewportWidth();
			const anchor = findAnchor(fragmentId);
			if (!anchor) {
				return window.__epubReader.goToPage(fallbackPageIndex);
			}

			const isPaged = getComputedStyle(document.documentElement).getPropertyValue('--USER__view').trim() === 'readium-paged-on';
			if (!isPaged) {
				anchor.scrollIntoView({ block: 'start', inline: 'nearest', behavior: 'instant' });
				return JSON.stringify({ pageCount: 1, currentPageIndex: 0, fragmentFound: true });
			}

			const anchorRect = anchor.getBoundingClientRect();
			const absoluteLeft = anchorRect.left + (scroller.scrollLeft || window.scrollX || 0);
			const pageIndex = Math.max(0, Math.min(metrics.pageCount - 1, Math.floor(absoluteLeft / viewportWidth)));
			scroller.scrollTo({ left: pageIndex * viewportWidth, top: 0, behavior: 'instant' });
			return JSON.stringify({ pageCount: metrics.pageCount, currentPageIndex: pageIndex, fragmentFound: true });
		}
	};

	window.addEventListener('load', () => window.__epubReader.refreshPagination());
	window.addEventListener('resize', () => window.__epubReader.refreshPagination());
})();
""";

	public static string Compose(EpubBook book, EpubSection section, EpubReaderSettings settings, string? htmlContentOverride = null)
	{
		ArgumentNullException.ThrowIfNull(book);
		ArgumentNullException.ThrowIfNull(section);
		ArgumentNullException.ThrowIfNull(settings);

		var cssVariables = ReaderCssVariableMapBuilder.Build(settings);
		var cssBuilder = new StringBuilder();
		foreach (var cssVariable in cssVariables)
		{
			cssBuilder.Append("\t\t").Append(cssVariable.Key).Append(": ").Append(cssVariable.Value).AppendLine(";");
		}

		var encodedTitle = WebUtility.HtmlEncode(book.Title);
		var encodedAuthor = WebUtility.HtmlEncode(book.Author);
		var htmlContent = string.IsNullOrWhiteSpace(htmlContentOverride) ? section.HtmlContent : htmlContentOverride;
		var additionalCss = string.IsNullOrWhiteSpace(settings.AdditionalCss)
			? string.Empty
			: Environment.NewLine + settings.AdditionalCss + Environment.NewLine;

		return $$"""
<!DOCTYPE html>
<html>
<head>
	<meta charset="utf-8" />
	<meta name="viewport" content="width=device-width, initial-scale=1.0" />
	<title>{{encodedTitle}}</title>
	<style>
		:root {
{{cssBuilder}}
		}
{{additionalCss}}

		html, body {
			margin: 0;
			padding: 0;
			width: 100%;
			height: 100%;
			background: var(--USER__backgroundColor);
			color: var(--USER__textColor);
			font-family: var(--USER__fontFamily);
			font-size: var(--USER__fontSize);
		}

		body {
			overflow-x: auto;
			overflow-y: auto;
		}

		#reader-flow {
			box-sizing: border-box;
			padding: 32px 24px 48px;
			line-height: 1.7;
			max-width: 860px;
			margin: 0 auto;
		}

		body.reader-paged {
			overflow: hidden;
		}

		body.reader-paged #reader-flow {
			max-width: none;
			margin: 0;
			height: 100vh;
			padding: 0;
			break-inside: avoid;
		}

		body.reader-paged #reader-flow > header,
		body.reader-paged #reader-flow > main {
			box-sizing: border-box;
			padding-left: 24px;
			padding-right: 24px;
		}

		body.reader-paged header,
		body.reader-paged main,
		body.reader-paged p,
		body.reader-paged blockquote,
		body.reader-paged figure,
		body.reader-paged table,
		body.reader-paged ul,
		body.reader-paged ol,
		body.reader-paged h1,
		body.reader-paged h2,
		body.reader-paged h3,
		body.reader-paged h4,
		body.reader-paged h5,
		body.reader-paged h6 {
			break-inside: avoid;
		}

		a:link { color: var(--USER__linkColor); }
		a:visited { color: var(--USER__visitedColor); }

		::selection {
			background: var(--USER__selectionBackgroundColor);
			color: var(--USER__selectionTextColor);
		}

		header {
			border-bottom: 1px solid color-mix(in srgb, var(--USER__textColor) 18%, transparent);
			margin-bottom: 24px;
			padding-bottom: 12px;
		}

		.smallcaps {
			font-size: 0.8rem;
			letter-spacing: 0.12em;
			text-transform: uppercase;
			opacity: 0.72;
		}

		h1 {
			font-size: 1.9rem;
			margin: 0;
		}
	</style>
	<script>
		{{paginationScript}}
	</script>
</head>
<body>
	<div id="reader-flow">
		<header>
			<div class="smallcaps">{{encodedAuthor}}</div>
			<h1>{{WebUtility.HtmlEncode(section.Title)}}</h1>
		</header>
		<main>
			{{htmlContent}}
		</main>
	</div>
</body>
</html>
""";
	}
}