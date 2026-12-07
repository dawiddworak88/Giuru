using Foundation.Extensions.Exceptions;
using Media.Api.Configurations;
using Media.Api.Services.Pdfs;
using Media.Api.v1.Areas.Media.ResultModels;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Giuru.UnitTests.Media.Pdfs
{
    public class PdfServiceTests
    {
        private const string GotenbergUrl = "http://gotenberg.test";

        private readonly GotenbergHandler _gotenberg = new GotenbergHandler();

        [Fact]
        public async Task ToPdfAsync_WhenTheFileIsAPdf_ReturnsItWithoutGotenberg()
        {
            var pdf = Pdf("manual");

            var result = await ToPdfAsync("manual.pdf", "application/pdf", pdf);

            Assert.Equal(pdf, result);
            Assert.Empty(_gotenberg.Requests);
        }

        [Fact]
        public async Task ToPdfAsync_WhenTheZipHasOnePdf_ReturnsItWithoutGotenberg()
        {
            var pdf = Pdf("only");

            var result = await ToPdfAsync("CO-FER(INS).zip", "application/zip", Zip(("only.pdf", pdf), ("photo.jpg", new byte[] { 1 })));

            Assert.Equal(pdf, result);
            Assert.Empty(_gotenberg.Requests);
        }

        [Fact]
        public async Task ToPdfAsync_WhenTheZipHasManyPdfs_MergesThemInNameOrder()
        {
            var zip = Zip(("b.pdf", Pdf("b")), ("__MACOSX/._a.pdf", Pdf("mac")), ("a.pdf", Pdf("a")));

            var result = await ToPdfAsync("CO-FER(INS).zip", "application/zip", zip);

            Assert.Equal(GotenbergHandler.Merged, result);
            var request = Assert.Single(_gotenberg.Requests);
            Assert.Equal($"{GotenbergUrl}/forms/pdfengines/merge", request.Url);
            Assert.Equal(new[] { "a", "b" }, request.Files);
        }

        [Theory]
        [InlineData("3D Model cross-section.zip", "application/zip")]
        [InlineData("photo.jpg", "image/jpeg")]
        public async Task ToPdfAsync_WhenThereIsNoPdf_ReturnsNull(string filename, string contentType)
        {
            var file = contentType == "application/zip" ? Zip(("model.step", new byte[] { 1 })) : new byte[] { 1 };

            Assert.Null(await ToPdfAsync(filename, contentType, file));
        }

        [Fact]
        public async Task ToPdfAsync_WhenTheZipIsBroken_ThrowsUnprocessableEntity()
        {
            var ex = await Assert.ThrowsAsync<CustomException>(() => ToPdfAsync("broken.zip", "application/zip", new byte[] { 1, 2, 3 }));

            Assert.Equal((int)HttpStatusCode.UnprocessableEntity, ex.StatusCode);
        }

        [Fact]
        public async Task ToPdfAsync_WhenThePdfsAreTooLarge_ThrowsUnprocessableEntityWithoutGotenberg()
        {
            var zip = Zip(("a.pdf", new byte[51 * 1024 * 1024]), ("b.pdf", Pdf("b")));

            var ex = await Assert.ThrowsAsync<CustomException>(() => ToPdfAsync("big.zip", "application/zip", zip));

            Assert.Equal((int)HttpStatusCode.UnprocessableEntity, ex.StatusCode);
            Assert.Empty(_gotenberg.Requests);
        }

        [Fact]
        public async Task ToPdfAsync_WhenGotenbergFails_ThrowsBadGateway()
        {
            _gotenberg.Status = HttpStatusCode.ServiceUnavailable;

            var ex = await Assert.ThrowsAsync<CustomException>(() =>
                ToPdfAsync("CO-FER(INS).zip", "application/zip", Zip(("a.pdf", Pdf("a")), ("b.pdf", Pdf("b")))));

            Assert.Equal((int)HttpStatusCode.BadGateway, ex.StatusCode);
        }

        private Task<byte[]> ToPdfAsync(string filename, string contentType, byte[] file)
        {
            var service = new PdfService(
                new HttpClient(_gotenberg),
                Options.Create(new AppSettings { GotenbergUrl = GotenbergUrl }),
                NullLogger<PdfService>.Instance);

            return service.ToPdfAsync(new MediaFileServiceModel { Id = Guid.NewGuid(), Filename = filename, ContentType = contentType, File = file }, CancellationToken.None);
        }

        private static byte[] Pdf(string name)
        {
            return Encoding.ASCII.GetBytes($"%PDF-1.4 {name}");
        }

        private static byte[] Zip(params (string Name, byte[] Content)[] entries)
        {
            using var stream = new MemoryStream();

            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                foreach (var (name, content) in entries)
                {
                    using var entry = archive.CreateEntry(name).Open();
                    entry.Write(content);
                }
            }

            return stream.ToArray();
        }

        private sealed class GotenbergHandler : HttpMessageHandler
        {
            public static readonly byte[] Merged = Encoding.ASCII.GetBytes("%PDF-1.4 merged");

            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

            public List<(string Url, string[] Files)> Requests { get; } = new List<(string Url, string[] Files)>();

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var parts = ((MultipartFormDataContent)request.Content).ToList();
                var files = new List<string>();

                foreach (var part in parts.OrderBy(x => x.Headers.ContentDisposition.FileName))
                {
                    files.Add((await part.ReadAsStringAsync(cancellationToken)).Replace("%PDF-1.4 ", string.Empty));
                }

                Requests.Add((request.RequestUri.ToString(), files.ToArray()));

                return new HttpResponseMessage(Status) { Content = new ByteArrayContent(Merged) };
            }
        }
    }
}
