using System;
using System.Threading.Tasks;
using Azure;
using Azure.Storage.Blobs;
using Microsoft.Azure.Functions.Worker;
using static MicroflowModels.Constants;

namespace Microflow.Logging
{
    /// <summary>
    /// Serializable input for the blob logging activity. Replaces the ValueTuple input which
    /// deserializes with null elements in the isolated worker.
    /// </summary>
    public class BlobLogRequestInput
    {
        public string BlobName { get; set; }
        public string Data { get; set; }
        public bool IsRequest { get; set; }
    }

    public static class BlobLogResponseActivity
    {
        [Function(CallNames.LogMicroflowHttpData)]
        public static async Task BlobLogResponse([ActivityTrigger] BlobLogRequestInput input)
        {
            string prefix = input.IsRequest ? "request-" : "response-";

            BlobContainerClient blobContainerClient = new("UseDevelopmentStorage=true", "microflow-httpdata");

            try
            {
                await blobContainerClient.UploadBlobAsync(prefix + input.BlobName, BinaryData.FromString(input.Data ?? string.Empty));
            }
            catch (RequestFailedException ex) when (ex.Status == 404)
            {
                await blobContainerClient.CreateIfNotExistsAsync();

                await BlobLogResponse(input);
            }
        }
    }
}
