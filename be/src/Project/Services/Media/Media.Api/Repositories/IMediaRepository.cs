using Microsoft.AspNetCore.Http;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Media.Api.Repositories
{
    public interface IMediaRepository
    {
        byte[] GetFile(string folder, string filename);
        Task<Stream> GetFileStreamAsync(string folder, string filename, CancellationToken cancellationToken);
        Task CreateFileAsync(Guid mediaItemVersionId, string folderName, IFormFile file, string filename);
    }
}
