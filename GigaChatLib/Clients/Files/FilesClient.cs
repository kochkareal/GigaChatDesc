using Lib.Dtos.Files;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Lib.Clients.Files
{
    public class FilesClient : IFilesClient
    {
        private readonly HttpClient _httpClient;

        public FilesClient(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<FilesListResponse> GetFilesAsync()
        {
            var response = await _httpClient.GetAsync("files");
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<FilesListResponse>(content);
        }

        public async Task<FileObject> UploadFileAsync(Stream fileStream, string fileName)
        {
            using var content = new MultipartFormDataContent();
            var streamContent = new StreamContent(fileStream);
            streamContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            content.Add(streamContent, "file", fileName);
            content.Add(new StringContent("general"), "purpose");

            var response = await _httpClient.PostAsync("files", content);
            response.EnsureSuccessStatusCode();
            var responseContent = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<FileObject>(responseContent);
        }

        public async Task DeleteFileAsync(string fileId)
        {
            var response = await _httpClient.PostAsync($"files/{fileId}/delete", null);
            response.EnsureSuccessStatusCode();
        }
    }
}