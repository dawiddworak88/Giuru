using System;
using System.IO;

namespace Media.Api.v1.Areas.Media.ResultModels
{
    public class MediaFileStreamServiceModel
    {
        public Guid Id { get; set; }
        public Stream Stream { get; set; }
        public string Filename { get; set; }
        public string ContentType { get; set; }
    }
}
