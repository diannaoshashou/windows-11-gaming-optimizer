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
}
