using MicroflowModels;
using Microsoft.Azure.Functions.Worker;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using static MicroflowModels.Constants;

namespace Microflow.Helpers
{
    /// <summary>
    /// Serializable replacement for the in-process Durable HTTP request.
    /// </summary>
    public class MicroflowDurableHttpRequest
    {
        public string Method { get; set; }
        public string Uri { get; set; }
        public string Content { get; set; }
        public int TimeoutSeconds { get; set; }
        public bool AsynchronousPatternEnabled { get; set; }
        public Dictionary<string, string> Headers { get; set; } = new();
    }

    /// <summary>
    /// Serializable replacement for the in-process Durable HTTP response.
    /// </summary>
    public class MicroflowDurableHttpResponse
    {
        public int StatusCode { get; set; }
        public string Content { get; set; }
        public Dictionary<string, string> Headers { get; set; } = new();
    }

    public static class MicroflowHttpHelper
    {
        /// <summary>
        /// Used to handle callout responses
        /// </summary>
        public static MicroflowHttpResponse GetMicroflowResponse(this MicroflowDurableHttpResponse durableHttpResponse, bool forwardPostData)
        {
            int statusCode = durableHttpResponse.StatusCode;

            if (statusCode <= 200 || ((statusCode > 201) && (statusCode < 300)))
            {
                return new MicroflowHttpResponse() { Success = true, HttpResponseStatusCode = statusCode, Content = forwardPostData ? durableHttpResponse.Content : string.Empty };
            }

            // if 201 created try get the location header to save it in the steps log
            if (statusCode != 201)
                return new MicroflowHttpResponse() { Success = false, HttpResponseStatusCode = statusCode };

            return durableHttpResponse.Headers.TryGetValue("location", out string location)
                ? new MicroflowHttpResponse() { Success = true, HttpResponseStatusCode = statusCode, Content = location }
                : new MicroflowHttpResponse() { Success = true, HttpResponseStatusCode = statusCode };
        }

        public static MicroflowDurableHttpRequest CreateMicroflowDurableHttpRequest(this HttpCall httpCall, string instanceId, MicroflowHttpResponse microflowHttpResponse)
        {
            MicroflowDurableHttpRequest newDurableHttpRequest;

            httpCall.CalculateGlobalKey();

            if (!httpCall.IsHttpGet)
            {
                MicroflowPostData postData = new()
                {
                    WorkflowName = httpCall.PartitionKey,
                    SubOrchestrationId = instanceId,
                    RunId = httpCall.RunId,
                    StepId = httpCall.StepId,
                    StepNumber = Convert.ToInt32(httpCall.RowKey),
                    MainOrchestrationId = httpCall.MainOrchestrationId,
                    Webhook = httpCall.EnableWebhook ? $"{CallNames.BaseUrl}/webhooks/{httpCall.WebhookId}" : null,
                    GlobalKey = httpCall.GlobalKey,
                    PostData = microflowHttpResponse.Content
                };

                string body = JsonSerializer.Serialize(postData);

                newDurableHttpRequest = new MicroflowDurableHttpRequest
                {
                    Method = HttpMethod.Post.Method,
                    Uri = httpCall.CalloutUrl,
                    TimeoutSeconds = httpCall.CalloutTimeoutSeconds,
                    Content = body,
                    AsynchronousPatternEnabled = httpCall.AsynchronousPollingEnabled
                };
            }
            else
            {
                newDurableHttpRequest = new MicroflowDurableHttpRequest
                {
                    Method = HttpMethod.Get.Method,
                    Uri = httpCall.CalloutUrl,
                    TimeoutSeconds = httpCall.CalloutTimeoutSeconds,
                    AsynchronousPatternEnabled = httpCall.AsynchronousPollingEnabled
                };
            }

            return newDurableHttpRequest;
        }

        public static void ParseUrlMicroflowData(IHttpCallWithRetries httpCall, string instanceId)
        {
            // do not replace the querystring if it is a post
            if(!httpCall.IsHttpGet)
            {
                return;
            }

            StringBuilder sb = new(httpCall.CalloutUrl);

            sb.Replace("<WorkflowName>", httpCall.PartitionKey);
            sb.Replace("<MainOrchestrationId>", httpCall.MainOrchestrationId);
            sb.Replace("<SubOrchestrationId>", instanceId);
            if(httpCall.EnableWebhook)
            {
                sb.Replace("<WebhookId>", $"{CallNames.BaseUrl}/webhooks/{httpCall.WebhookId}");
            }
            sb.Replace("<RunId>", httpCall.RunId);
            sb.Replace("<StepId>", httpCall.StepId);
            sb.Replace("<StepNumber>", httpCall.RowKey);
            sb.Replace("<GlobalKey>", httpCall.GlobalKey);

            httpCall.CalloutUrl = sb.ToString();
        }
    }

    /// <summary>
    /// Isolated worker replacement for the in-process built-in Durable HTTP callout.
    /// Performs a single HTTP request with HttpClient. The HTTP 202 async polling loop is
    /// re-implemented in the orchestrator so this activity stays a single call.
    /// </summary>
    public class MicroflowHttpCallActivity
    {
        private readonly IHttpClientFactory _httpClientFactory;

        public MicroflowHttpCallActivity(IHttpClientFactory httpClientFactory)
        {
            _httpClientFactory = httpClientFactory;
        }

        [Function(CallNames.HttpCallActivity)]
        public async Task<MicroflowDurableHttpResponse> HttpCallActivity([ActivityTrigger] MicroflowDurableHttpRequest request)
        {
            HttpClient client = _httpClientFactory.CreateClient();

            using HttpRequestMessage requestMessage = new(new HttpMethod(request.Method), request.Uri);

            if (!string.IsNullOrEmpty(request.Content))
            {
                requestMessage.Content = new StringContent(request.Content, Encoding.UTF8, "application/json");
            }

            if (request.Headers != null)
            {
                foreach (KeyValuePair<string, string> header in request.Headers)
                {
                    requestMessage.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }
            }

            using CancellationTokenSource cts = new(TimeSpan.FromSeconds(request.TimeoutSeconds <= 0 ? 100 : request.TimeoutSeconds));

            using HttpResponseMessage response = await client.SendAsync(requestMessage, cts.Token);

            MicroflowDurableHttpResponse result = new()
            {
                StatusCode = (int)response.StatusCode,
                Content = response.Content == null ? null : await response.Content.ReadAsStringAsync(cts.Token)
            };

            foreach (KeyValuePair<string, IEnumerable<string>> header in response.Headers)
            {
                result.Headers[header.Key.ToLowerInvariant()] = string.Join(",", header.Value);
            }

            if (response.Content != null)
            {
                foreach (KeyValuePair<string, IEnumerable<string>> header in response.Content.Headers)
                {
                    result.Headers[header.Key.ToLowerInvariant()] = string.Join(",", header.Value);
                }
            }

            return result;
        }
    }
}
