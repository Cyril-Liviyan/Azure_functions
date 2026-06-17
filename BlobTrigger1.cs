using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;

namespace Cloudshikshak.Function
{
    public class BlobTriggerCSharp
    {
        private readonly ILogger<BlobTriggerCSharp> _logger;

        public BlobTriggerCSharp(ILogger<BlobTriggerCSharp> logger)
        {
            _logger = logger;
        }

        [Function("BlobTriggerCSharp")]
        [BlobOutput("imageoutput/thumbnail-{name}", Connection = "demoaccount02_STORAGE")]
        public byte[] Run(
            [BlobTrigger("imageinput/{name}", Connection = "demoaccount02_STORAGE")] byte[] inputBlob,
            string name)
        {
            _logger.LogInformation($"New image uploaded in imageinput: {name} ({inputBlob.Length} bytes)");

            using var image = Image.Load(inputBlob);
            image.Mutate(x => x.Resize(new ResizeOptions
            {
                Size = new Size(100, 100),
                Mode = ResizeMode.Crop
            }));

            using var ms = new MemoryStream();
            image.SaveAsPng(ms);
            return ms.ToArray();
        }
    }
}