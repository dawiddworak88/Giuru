using Media.Api.v1.Areas.Media.ResultModels;
using System.Threading;
using System.Threading.Tasks;

namespace Media.Api.Services.Pdfs
{
    public interface IPdfService
    {
        Task<byte[]> ToPdfAsync(MediaFileServiceModel mediaFile, CancellationToken cancellationToken);
    }
}
