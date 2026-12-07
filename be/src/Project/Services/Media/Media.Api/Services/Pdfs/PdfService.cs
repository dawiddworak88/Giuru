using Foundation.Extensions.Exceptions;
using Media.Api.Configurations;
using Media.Api.v1.Areas.Media.ResultModels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace Media.Api.Services.Pdfs
{
    public class PdfService : IPdfService
    {
        private const string PdfExtension = ".pdf";
        private const string PdfContentType = "application/pdf";
        private const long MaxPdfsBytes = 100L * 1024 * 1024;

        private readonly HttpClient _httpClient;
        private readonly IOptions<AppSettings> _options;
        private readonly ILogger<PdfService> _logger;

        public PdfService(HttpClient httpClient, IOptions<AppSettings> options, ILogger<PdfService> logger)
        {
            _httpClient = httpClient;
            _options = options;
            _logger = logger;
        }

        public async Task<byte[]> ToPdfAsync(MediaFileServiceModel mediaFile, CancellationToken cancellationToken)
        {
            if (IsPdf(mediaFile.Filename, mediaFile.ContentType))
            {
                return mediaFile.File;
            }

            if (string.Equals(Path.GetExtension(mediaFile.Filename), ".zip", StringComparison.OrdinalIgnoreCase) is false)
            {
                return null;
            }

            var pdfs = ReadPdfsFromZip(mediaFile);

            if (pdfs.Count == 0)
            {
                return null;
            }

            if (pdfs.Count == 1)
            {
                return pdfs[0];
            }

            return await MergeAsync(mediaFile, pdfs, cancellationToken);
        }

        private static bool IsPdf(string filename, string contentType)
        {
            return string.Equals(contentType, PdfContentType, StringComparison.OrdinalIgnoreCase)
                || string.Equals(Path.GetExtension(filename), PdfExtension, StringComparison.OrdinalIgnoreCase);
        }

        private List<byte[]> ReadPdfsFromZip(MediaFileServiceModel mediaFile)
        {
            try
            {
                using var archive = new ZipArchive(new MemoryStream(mediaFile.File), ZipArchiveMode.Read);

                var entries = archive.Entries
                    .Where(x => x.FullName.StartsWith("__MACOSX/", StringComparison.OrdinalIgnoreCase) is false)
                    .Where(x => string.Equals(Path.GetExtension(x.Name), PdfExtension, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(x => x.FullName, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (entries.Sum(x => x.Length) > MaxPdfsBytes)
                {
                    throw new CustomException($"PDF files in {mediaFile.Filename} are larger than {MaxPdfsBytes / 1024 / 1024} MB", (int)HttpStatusCode.UnprocessableEntity);
                }

                return entries.Select(x =>
                {
                    using var entry = x.Open();
                    using var buffer = new MemoryStream();
                    entry.CopyTo(buffer);

                    return buffer.ToArray();
                }).ToList();
            }
            catch (InvalidDataException ex)
            {
                _logger.LogWarning(ex, "File {MediaId} {Filename} is not a readable ZIP", mediaFile.Id, mediaFile.Filename);

                throw new CustomException($"{mediaFile.Filename} is not a readable ZIP", (int)HttpStatusCode.UnprocessableEntity);
            }
        }

        private async Task<byte[]> MergeAsync(MediaFileServiceModel mediaFile, IReadOnlyList<byte[]> pdfs, CancellationToken cancellationToken)
        {
            using var content = new MultipartFormDataContent();

            for (var i = 0; i < pdfs.Count; i++)
            {
                var part = new ByteArrayContent(pdfs[i]);
                part.Headers.ContentType = new MediaTypeHeaderValue(PdfContentType);
                content.Add(part, "files", $"{i:D4}{PdfExtension}");
            }

            try
            {
                var url = $"{_options.Value.GotenbergUrl?.TrimEnd('/')}/forms/pdfengines/merge";

                using var response = await _httpClient.PostAsync(url, content, cancellationToken);
                response.EnsureSuccessStatusCode();

                return await response.Content.ReadAsByteArrayAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException
                                       || ex is TaskCanceledException && cancellationToken.IsCancellationRequested is false)
            {
                _logger.LogError(ex, "Gotenberg could not merge {Count} PDF files of {MediaId} {Filename}", pdfs.Count, mediaFile.Id, mediaFile.Filename);

                throw new CustomException("The PDF files could not be merged", (int)HttpStatusCode.BadGateway);
            }
        }
    }
}
