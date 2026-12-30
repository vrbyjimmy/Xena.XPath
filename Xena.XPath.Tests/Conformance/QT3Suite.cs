// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Formats.Tar;
using System.IO.Compression;

namespace Xena.XPath.Tests.Conformance;

/// <summary>
/// The W3C QT3 test suite (github.com/w3c/qt3tests) at the commit the accepted failures were measured on. It is too
/// big for the repository (80 MB), so the first run downloads that commit into a cache directory of the machine
/// (<c>QT3_CACHE</c>, else <c>xena/qt3tests-&lt;commit&gt;</c> of the user's cache folder) and the later runs use it.
/// </summary>
internal static class QT3Suite
{
    /// <summary>The commit of qt3tests (2026-05-14), the one phoxtrot measured its accepted failures on.</summary>
    public const string Commit = "201a6e466940cdfc727f4babfedcde5332b9f578";

    private static readonly SemaphoreSlim DownloadLock = new(1, 1);

    /// <summary>Gets the suite directory, downloading the suite when it is not there yet.</summary>
    public static async Task<string> GetDirectoryAsync()
    {
        var cache = Environment.GetEnvironmentVariable("QT3_CACHE") is { Length: > 0 } value
            ? value
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "xena");
        var dir = Path.Combine(cache, "qt3tests-" + Commit);
        await DownloadLock.WaitAsync();
        try
        {
            if (!File.Exists(Path.Combine(dir, "catalog.xml")))
            {
                await DownloadAsync(dir);
            }
        }
        finally
        {
            DownloadLock.Release();
        }

        return dir;
    }

    /// <summary>Download the archive of the commit and unpack it into a temporary folder, then move that to its place.</summary>
    private static async Task DownloadAsync(string dir)
    {
        var parent = Path.GetDirectoryName(dir)!;
        Directory.CreateDirectory(parent);
        var temp = Path.Combine(parent, "qt3tests-download-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
            using (var response = await client.GetAsync("https://codeload.github.com/w3c/qt3tests/tar.gz/" + Commit, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                await using var gzip = new GZipStream(await response.Content.ReadAsStreamAsync(), CompressionMode.Decompress);
                Directory.CreateDirectory(temp);
                await TarFile.ExtractToDirectoryAsync(gzip, temp, overwriteFiles: false);
            }

            // The archive holds one folder, qt3tests-<commit>
            var root = Directory.GetDirectories(temp).Single();
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }

            Directory.Move(root, dir);
        }
        finally
        {
            if (Directory.Exists(temp))
            {
                Directory.Delete(temp, recursive: true);
            }
        }
    }
}
