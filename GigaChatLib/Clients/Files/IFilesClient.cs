using Lib.Dtos.Files;

namespace Lib.Clients.Files
{
    public interface IFilesClient
    {
        Task<FilesListResponse> GetFilesAsync();
        Task<FileObject> UploadFileAsync(Stream fileStream, string fileName);
        Task DeleteFileAsync(string fileId);
    }
}