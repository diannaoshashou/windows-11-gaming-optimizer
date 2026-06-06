using Microsoft.Win32;
using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Windows11GamingOptimizer;

internal static class FileTools
{
    public static DirectoryCleanupPreview PreviewDirectory(string path, Action<string> log)
    {
        var preview = new DirectoryCleanupPreview { Path = path };
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            log("Directory does not exist for preview: " + path);
            return preview;
        }

        PreviewDirectoryRecursive(path, preview, log);
        return preview;
    }

    public static int CleanDirectory(string path, Action<string> log)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            log("Directory does not exist: " + path);
            return 0;
        }

        var deleted = 0;
        foreach (var item in Directory.EnumerateFileSystemEntries(path))
        {
            try
            {
                var attributes = File.GetAttributes(item);
                if ((attributes & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint)
                {
                    log("Skipped reparse point: " + item);
                    continue;
                }

                if ((attributes & FileAttributes.Directory) == FileAttributes.Directory)
                {
                    deleted += CleanDirectory(item, log);
                    Directory.Delete(item, false);
                    deleted++;
                }
                else
                {
                    File.SetAttributes(item, attributes & ~FileAttributes.ReadOnly);
                    File.Delete(item);
                    deleted++;
                }
            }
            catch (Exception ex)
            {
                log("Skipped temp item: " + item + " - " + ex.Message);
            }
        }

        return deleted;
    }

    private static void PreviewDirectoryRecursive(string path, DirectoryCleanupPreview preview, Action<string> log)
    {
        IEnumerable<string> items;
        try
        {
            items = Directory.EnumerateFileSystemEntries(path).ToList();
        }
        catch (Exception ex)
        {
            log("Could not preview directory: " + path + " - " + ex.Message);
            return;
        }

        foreach (var item in items)
        {
            try
            {
                var attributes = File.GetAttributes(item);
                if ((attributes & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint)
                {
                    preview.SkippedReparsePointCount++;
                    continue;
                }

                if ((attributes & FileAttributes.Directory) == FileAttributes.Directory)
                {
                    preview.DirectoryCount++;
                    PreviewDirectoryRecursive(item, preview, log);
                }
                else
                {
                    preview.FileCount++;
                    preview.TotalBytes += new FileInfo(item).Length;
                }
            }
            catch (Exception ex)
            {
                log("Skipped temp preview item: " + item + " - " + ex.Message);
            }
        }
    }
}
