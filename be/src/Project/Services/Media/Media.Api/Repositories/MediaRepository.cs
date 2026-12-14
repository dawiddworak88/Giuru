using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Media.Api.Configurations;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Media.Api.Repositories
{
    public class MediaRepository : IMediaRepository
    {
        private readonly IOptions<AppSettings> _configuration;
        private readonly BlobClientOptions _blobClientOptions;

        public MediaRepository(
            IOptions<AppSettings> configuration)
        {
            _configuration = configuration;
            _blobClientOptions = CreateBlobClientOptions(configuration.Value.UseLegacyBlobServiceApiVersion);
        }

        public byte[] GetFile(string folder, string filename)
        {
            var blobServiceClient = new BlobServiceClient(_configuration.Value.StorageConnectionString, _blobClientOptions);

            var containerClient = blobServiceClient.GetBlobContainerClient(folder);

            if (containerClient != null)
            {
                using (var ms = new MemoryStream())
                {
                    containerClient.GetBlobClient(filename).DownloadTo(ms);

                    return ms.ToArray();
                }
            }

            return default;
        }

        // Reads the blob lazily in chunks instead of buffering the whole file. The stream is seekable,
        // so the caller can serve HTTP range requests.
        public async Task<Stream> GetFileStreamAsync(string folder, string filename, CancellationToken cancellationToken)
        {
            var blobServiceClient = new BlobServiceClient(_configuration.Value.StorageConnectionString, _blobClientOptions);

            var blobClient = blobServiceClient.GetBlobContainerClient(folder).GetBlobClient(filename);

            return await blobClient.OpenReadAsync(new BlobOpenReadOptions(allowModifications: false), cancellationToken);
        }

        public async Task CreateFileAsync(Guid mediaItemVersionId, string folderName, IFormFile file, string filename)
        {
            var container = new BlobContainerClient(_configuration.Value.StorageConnectionString, folderName, _blobClientOptions);

            await container.CreateIfNotExistsAsync();

            var blob = container.GetBlobClient($"{mediaItemVersionId}{Path.GetExtension(filename)}");

            if (!blob.Exists())
            {
                using (var stream = file.OpenReadStream())
                {
                    blob.Upload(stream);
                }
            }
        }

        private static BlobClientOptions CreateBlobClientOptions(bool useLegacyBlobServiceApiVersion)
        {
            if (useLegacyBlobServiceApiVersion)
            {
                return new BlobClientOptions(BlobClientOptions.ServiceVersion.V2024_05_04);
            }

            return new BlobClientOptions();
        }
    }
}
