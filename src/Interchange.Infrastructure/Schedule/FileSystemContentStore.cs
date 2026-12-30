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

using Interchange.Application.Schedule;
using Interchange.Domain.Schedule;

namespace Interchange.Infrastructure.Schedule;

internal sealed class FileSystemContentStore(string root) : IContentStore
{
    public const string DefaultRoot = "/data/feeds";

    public string Root { get; } = Path.GetFullPath(root);

    public async Task<StoredContent> StoreAsync(Stream content, CancellationToken ct)
    {
        Directory.CreateDirectory(Root);
        var tempPath = Path.Combine(Root, $".incoming-{Guid.NewGuid():N}.tmp");
        try
        {
            var hash = await HashingFileWriter.WriteAsync(content, tempPath, ct);
            var finalPath = PathOf(hash);
            if (!File.Exists(finalPath))
            {
                try
                {
                    File.Move(tempPath, finalPath, overwrite: false);
                }
                catch (IOException) when (File.Exists(finalPath))
                {
                }
            }
            return new StoredContent(hash, finalPath);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    public Task<StoredContent?> OpenAsync(ContentHash hash, CancellationToken ct)
    {
        var path = PathOf(hash);
        return Task.FromResult(File.Exists(path) ? new StoredContent(hash, path) : null);
    }

    private string PathOf(ContentHash hash) => Path.Combine(Root, $"{hash.Value}.zip");
}
