using ScreenSave.Helpers;

namespace ScreenSave.Services;

public class FileMetadataService
{
    public Task<FileMetadata?> GetMetadataAsync(string filePath, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (!File.Exists(filePath)) return null;
                var info = new FileInfo(filePath);
                return new FileMetadata
                {
                    FileName = info.Name,
                    FullPath = info.FullName,
                    Extension = info.Extension.ToLowerInvariant(),
                    FileSize = info.Length,
                    CreatedAt = DateTimeHelper.ToUtc(info.CreationTime),
                    ModifiedAt = DateTimeHelper.ToUtc(info.LastWriteTime)
                };
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }, cancellationToken);
    }
}
