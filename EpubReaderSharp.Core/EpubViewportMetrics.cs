namespace EpubReaderSharp;

public sealed record EpubViewportMetrics(double Width, double Height)
{
	public bool HasArea => Width > 0 && Height > 0;
}