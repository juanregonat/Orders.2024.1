using System.Net;
using Google;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Storage.V1;


/*VERSION IA PARA GOOGLE STORAGE*/

namespace Orders.Backend.Helpers
{
    public class FileStorage : IFileStorage
    {
        private readonly StorageClient _storageClient;
        private readonly string _bucketName;

        public FileStorage(IConfiguration configuration)
        {
            var section = configuration.GetSection("GoogleCloudStorage");
            _bucketName = section["BucketName"]!;

            var clientEmail = section["client_email"]!;
            var privateKey = section["private_key"]!.Replace("\\n", "\n");
            var projectId = section["project_id"];

            var saCredential = new ServiceAccountCredential(
                new ServiceAccountCredential.Initializer(clientEmail)
                {
                    ProjectId = projectId
                }.FromPrivateKey(privateKey)
            );

            var credential = GoogleCredential.FromServiceAccountCredential(saCredential);
            _storageClient = StorageClient.Create(credential);

        }

        public async Task RemoveFileAsync(string path, string containerName)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            var fileName = Uri.TryCreate(path, UriKind.Absolute, out var uri)
                ? Path.GetFileName(uri.AbsolutePath)
                : Path.GetFileName(path);

            var objectName = $"{containerName.Trim('/')}/{fileName}";

            try
            {
                await _storageClient.DeleteObjectAsync(_bucketName, objectName);
            }
            catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.NotFound)
            {
                // Equivale a DeleteIfExistsAsync de Azure: si no existe, no lanza excepción
            }
        }

        public async Task<string> SaveFileAsync(byte[] content, string extention, string containerName)
        {
            var normalizedExt = extention.StartsWith('.') ? extention : $".{extention}";
            var fileName = $"{Guid.NewGuid()}{normalizedExt}";
            var objectName = $"{containerName.Trim('/')}/{fileName}";

            using (var ms = new MemoryStream(content))
            {
                await _storageClient.UploadObjectAsync(
                    bucket: _bucketName,
                    objectName: objectName,
                    contentType: GetContentType(normalizedExt),
                    source: ms
                );
            }

            return $"https://storage.googleapis.com/{_bucketName}/{objectName}";
        }

        private static string GetContentType(string extension) => extension.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".svg" => "image/svg+xml",
            ".pdf" => "application/pdf",
            _ => "application/octet-stream"
        };
    }
}

/* VERSION ORIGINAL CON AZURE STORAGE
namespace Orders.Backend.Helpers
{
    public class FileStorage : IFileStorage
    {
        private readonly string _connectionString;

        public FileStorage(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("AzureStorage")!;
        }

        public async Task RemoveFileAsync(string path, string containerName)
        {
            var client = new BlobContainerClient(_connectionString, containerName);
            await client.CreateIfNotExistsAsync();
            var fileName = Path.GetFileName(path);
            var blob = client.GetBlobClient(fileName);
            await blob.DeleteIfExistsAsync();
        }

        public async Task<string> SaveFileAsync(byte[] content, string extention, string containerName)
        {
            var client = new BlobContainerClient(_connectionString, containerName);
            await client.CreateIfNotExistsAsync();
            client.SetAccessPolicy(PublicAccessType.Blob);
            var fileName = $"{Guid.NewGuid()}{extention}";
            var blob = client.GetBlobClient(fileName);

            using (var ms = new MemoryStream(content))
            {
                await blob.UploadAsync(ms);
            }

            return blob.Uri.ToString();
        }
    }
}
*/

