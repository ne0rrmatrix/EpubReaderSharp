using System.IO.Compression;
using System.Text;
using EpubReaderSharp;

namespace EpubReaderSharp.Tests;

public class EpubArchiveBookLoaderTests
{
	[Fact]
	public async Task LoadAsync_reads_metadata_spine_and_nested_toc_entries_from_epub_archive()
	{
		var loader = new EpubArchiveBookLoader();
		await using var archiveStream = CreateEpubArchive();

		var book = await loader.LoadAsync(archiveStream);

		Assert.Equal("urn:test:reader", book.Id);
		Assert.Equal("Sample Reader Book", book.Title);
		Assert.Equal("Sample Author", book.Author);
		Assert.Equal(2, book.Sections.Count);
		Assert.Equal("chapter-1", book.Sections[0].Id);
		Assert.Contains("First chapter body", book.Sections[0].HtmlContent, StringComparison.Ordinal);
		Assert.Single(book.TableOfContents);
		Assert.Equal("Opening", book.TableOfContents[0].Title);
		Assert.Single(book.TableOfContents[0].Children);
		Assert.Equal("chapter-2", book.TableOfContents[0].Children[0].SectionId);
		Assert.Equal("part-a", book.TableOfContents[0].Children[0].FragmentId);
	}

	[Fact]
	public async Task LoadAsync_inlines_archive_relative_image_references_as_data_uris()
	{
		var loader = new EpubArchiveBookLoader();
		await using var archiveStream = CreateEpubArchive();

		var book = await loader.LoadAsync(archiveStream);

		Assert.Contains("data:image/png;base64,", book.Sections[0].HtmlContent, StringComparison.Ordinal);
		Assert.DoesNotContain("titlepage.png", book.Sections[0].HtmlContent, StringComparison.Ordinal);
	}

	[Fact]
	public async Task ApplySettingsAsync_includes_embedded_font_css_in_rendered_document()
	{
		var controller = new EpubReaderController();
		await controller.OpenBookAsync(new EpubBook(
			"book-1",
			"Demo",
			"Author",
			[
				new EpubSection("intro", "Introduction", "<p>Intro</p>")
			]));
		var settings = EpubReaderSettings.Default with
		{
			FontFamily = "'ReaderGeorgia', serif",
			AdditionalCss = "@font-face { font-family: 'ReaderGeorgia'; src: url(data:font/ttf;base64,AAAA) format('truetype'); }"
		};

		var renderState = await controller.ApplySettingsAsync(settings);

		Assert.Contains("@font-face", renderState.Html, StringComparison.Ordinal);
		Assert.Contains("ReaderGeorgia", renderState.Html, StringComparison.Ordinal);
	}

	static MemoryStream CreateEpubArchive()
	{
		var stream = new MemoryStream();
		using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
		{
			AddEntry(archive, "mimetype", "application/epub+zip");
			AddEntry(archive, "META-INF/container.xml", """
<?xml version="1.0" encoding="utf-8"?>
<container xmlns="urn:oasis:names:tc:opendocument:xmlns:container" version="1.0">
  <rootfiles>
    <rootfile full-path="OPS/content.opf" media-type="application/oebps-package+xml" />
  </rootfiles>
</container>
""");
			AddEntry(archive, "OPS/content.opf", """
<?xml version="1.0" encoding="utf-8"?>
<package xmlns="http://www.idpf.org/2007/opf" version="3.0" unique-identifier="book-id">
  <metadata xmlns:dc="http://purl.org/dc/elements/1.1/">
    <dc:identifier id="book-id">urn:test:reader</dc:identifier>
    <dc:title>Sample Reader Book</dc:title>
    <dc:creator>Sample Author</dc:creator>
  </metadata>
  <manifest>
    <item id="nav" href="nav.xhtml" media-type="application/xhtml+xml" properties="nav" />
    <item id="chapter-1" href="text/chapter-1.xhtml" media-type="application/xhtml+xml" />
    <item id="chapter-2" href="text/chapter-2.xhtml" media-type="application/xhtml+xml" />
		<item id="titlepage" href="images/titlepage.png" media-type="image/png" />
  </manifest>
  <spine>
    <itemref idref="chapter-1" />
    <itemref idref="chapter-2" />
  </spine>
</package>
""");
			AddEntry(archive, "OPS/nav.xhtml", """
<?xml version="1.0" encoding="utf-8"?>
<html xmlns="http://www.w3.org/1999/xhtml" xmlns:epub="http://www.idpf.org/2007/ops">
  <body>
    <nav epub:type="toc" id="toc">
      <ol>
        <li>
          <a href="text/chapter-1.xhtml">Opening</a>
          <ol>
            <li>
              <a href="text/chapter-2.xhtml#part-a">Part A</a>
            </li>
          </ol>
        </li>
      </ol>
    </nav>
  </body>
</html>
""");
			AddEntry(archive, "OPS/text/chapter-1.xhtml", """
<?xml version="1.0" encoding="utf-8"?>
<html xmlns="http://www.w3.org/1999/xhtml">
  <head>
    <title>Chapter One</title>
  </head>
  <body>
    <h1>Chapter One</h1>
		<img src="../images/titlepage.png" alt="Title page" />
    <p>First chapter body.</p>
  </body>
</html>
""");
			AddEntry(archive, "OPS/text/chapter-2.xhtml", """
<?xml version="1.0" encoding="utf-8"?>
<html xmlns="http://www.w3.org/1999/xhtml">
  <head>
    <title>Chapter Two</title>
  </head>
  <body>
    <h1>Chapter Two</h1>
    <p id="part-a">Second chapter body.</p>
  </body>
</html>
""");
			AddBinaryEntry(archive, "OPS/images/titlepage.png", [0x89, 0x50, 0x4E, 0x47]);
		}

		stream.Position = 0;
		return stream;
	}

	static void AddEntry(ZipArchive archive, string path, string content)
	{
		var entry = archive.CreateEntry(path);
		using var writer = new StreamWriter(entry.Open(), Encoding.UTF8, 1024, leaveOpen: false);
		writer.Write(content);
	}

	static void AddBinaryEntry(ZipArchive archive, string path, byte[] content)
	{
		var entry = archive.CreateEntry(path);
		using var stream = entry.Open();
		stream.Write(content);
	}
}
