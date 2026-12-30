// Copyright 2026 gibbiemonster
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System.Net;
using Google;
using Google.Cloud.Storage.V1;
using Interchange.Application.Schedule;
using Interchange.Domain.Schedule;

namespace Interchange.Infrastructure.Schedule;

internal sealed class GcsContentStore(StorageClient storage, string bucket, string prefix, string workingDirectory) : IContentStore
{
    public const string DefaultPrefix = "archives/";
    public const string WorkingCopyPattern = ".work-*.zip";
    public static readonly TimeSpan StaleWorkingCopyAge = TimeSpan.FromHours(1);
    private const string ZipContentType = "application/zip";

    private int _swept;

    public string WorkingDirectory { get; } = Path.GetFullPath(workingDirectory);

    public string ObjectName(ContentHash hash) => $"{prefix}{hash.Value}.zip";

    public async Task<StoredContent> StoreAsync(Stream content, CancellationToken ct)
    {
        var workingCopy = NewWorkingCopy();
        try
        {
            var hash = await HashingFileWriter.WriteAsync(content, workingCopy, ct);
            await UploadIfAbsentAsync(ObjectName(hash), workingCopy, ct);
            return new StoredContent(hash, workingCopy, () => Delete(workingCopy));
        }
        catch
        {
            File.Delete(workingCopy);
            throw;
        }
    }

    public async Task<StoredContent?> OpenAsync(ContentHash hash, CancellationToken ct)
    {
        var workingCopy = NewWorkingCopy();
        try
        {
            await using (var file = File.Create(workingCopy))
                await storage.DownloadObjectAsync(bucket, ObjectName(hash), file, cancellationToken: ct);
            return new StoredContent(hash, workingCopy, () => Delete(workingCopy));
        }
        catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.NotFound)
        {
            File.Delete(workingCopy);
            return null;
        }
        catch
        {
            File.Delete(workingCopy);
            throw;
        }
    }

    private string NewWorkingCopy()
    {
        Directory.CreateDirectory(WorkingDirectory);
        if (Interlocked.Exchange(ref _swept, 1) == 0) DeleteStaleWorkingCopies();
        return Path.Combine(WorkingDirectory, $".work-{Guid.NewGuid():N}.zip");
    }

    private void DeleteStaleWorkingCopies()
    {
        var cutoff = DateTime.UtcNow - StaleWorkingCopyAge;
        foreach (var path in Directory.EnumerateFiles(WorkingDirectory, WorkingCopyPattern, SearchOption.TopDirectoryOnly))
        {
            try
            {
                if (File.GetLastWriteTimeUtc(path) < cutoff) File.Delete(path);
            }
            catch (IOException)
            {
            }
        }
    }

    private async Task UploadIfAbsentAsync(string objectName, string path, CancellationToken ct)
    {
        await using var file = File.OpenRead(path);
        try
        {
            await storage.UploadObjectAsync(bucket, objectName, ZipContentType, file,
                new UploadObjectOptions { IfGenerationMatch = 0 }, ct);
        }
        catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.PreconditionFailed)
        {
        }
    }

    private static ValueTask Delete(string path)
    {
        File.Delete(path);
        return ValueTask.CompletedTask;
    }
}
