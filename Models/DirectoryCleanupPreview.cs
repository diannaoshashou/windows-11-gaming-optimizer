namespace Windows11GamingOptimizer;

internal sealed class DirectoryCleanupPreview
{
    public string Path { get; set; } = "";
    public int FileCount { get; set; }
    public int DirectoryCount { get; set; }
    public int SkippedReparsePointCount { get; set; }
    public long TotalBytes { get; set; }

    public string Summary =>
        $"{Path}\r\nFiles: {FileCount}, Directories: {DirectoryCount}, Reparse points skipped: {SkippedReparsePointCount}, Approx bytes: {TotalBytes:N0}";
}
