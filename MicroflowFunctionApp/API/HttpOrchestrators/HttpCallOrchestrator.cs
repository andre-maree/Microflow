using System;
using System.Threading.Tasks;
using Microflow.Helpers;
using MicroflowModels;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Entities;
#if DEBUG || RELEASE || !DEBUG_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_STEPCOUNT
using static MicroflowModels.Constants;
#endif

namespace Microflow.HttpOrchestrators
{
    /// <summary>
    /// POCO input for the HttpCallOrchestrator. Replaces a ValueTuple because the isolated worker
    /// System.Text.Json serializer does not serialize ValueTuple fields (Item1/Item2), which would
    /// deserialize to null in the sub-orchestration.
    /// </summary>
    public class HttpCallOrchestratorInput
    {
        public HttpCall HttpCall { get; set; }
        public MicroflowHttpResponse RunObjectResponse { get; set; }
    }

    public static class MicroflowHttpCall
    {
        /// <summary>
        /// Inline http call, wait for response
        /// </summary>
        [Function(CallNames.HttpCallOrchestrator)]
        public static async Task<MicroflowHttpResponse> HttpCallOrchestrator([OrchestrationTrigger] TaskOrchestrationContext context)
        {
            HttpCallOrchestratorInput input = context.GetInput<HttpCallOrchestratorInput>();
            HttpCall httpCall = input.HttpCall;
            MicroflowHttpResponse runObjectResponse = input.RunObjectResponse;

            #region Optional: no stepcount
#if DEBUG || RELEASE || !DEBUG_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_STEPCOUNT
            //////////////////////////////////////
            bool doneAdd = false;
            bool doneSubtract = false;
            EntityInstanceId countId = new(MicroflowEntities.StepCount, httpCall.PartitionKey + httpCall.RowKey);
            ////////////////////////////////////////////////
#endif
            #endregion

            try
            {
                MicroflowDurableHttpRequest durableHttpRequest = httpCall.CreateMicroflowDurableHttpRequest(context.InstanceId, runObjectResponse ?? new MicroflowHttpResponse());

                #region Optional: no stepcount
#if DEBUG || RELEASE || !DEBUG_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_STEPCOUNT
                //////////////////////////////////////
                // set the per step in-progress count to count+1
                await context.Entities.SignalEntityAsync(countId, MicroflowEntityKeys.Add);
                doneAdd = true;
                ////////////////////////////////////////////////
#endif
                #endregion

                // log start
                if (!httpCall.IsHttpGet)
                {
                    Task logTask = LogMicroflowHttpData(context, durableHttpRequest.Content, httpCall.PartitionKey, httpCall.RowKey, httpCall.RunId, true);

                    MicroflowDurableHttpResponse startResponse = await CallHttpWithPolling(context, durableHttpRequest);

                    await logTask;

                    await AfterCallout(context, httpCall, startResponse
#if DEBUG || RELEASE || !DEBUG_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_STEPCOUNT
                        , countId
#endif
                        );

                    doneSubtract = true;

                    return startResponse.GetMicroflowResponse(httpCall.ForwardResponseData);
                }
                else
                {
                    MicroflowDurableHttpResponse getResponse = await CallHttpWithPolling(context, durableHttpRequest);

                    await AfterCallout(context, httpCall, getResponse
#if DEBUG || RELEASE || !DEBUG_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_STEPCOUNT
                        , countId
#endif
                        );

                    doneSubtract = true;

                    return getResponse.GetMicroflowResponse(httpCall.ForwardResponseData);
                }
            }
            catch (TimeoutException)
            {
                if (!httpCall.StopOnCalloutFailure)
                {
                    return new MicroflowHttpResponse()
                    {
                        CalloutOrWebhook = CalloutOrWebhook.Callout,
                        Success = false,
                        HttpResponseStatusCode = -408,
                        Content = $"Callout to {httpCall.CalloutUrl} timed out"
                    };
                }

                throw;
            }
            catch (Exception e)
            {
                if (!httpCall.StopOnCalloutFailure)
                {
                    return new MicroflowHttpResponse()
                    {
                        CalloutOrWebhook = CalloutOrWebhook.Callout,
                        Success = false,
                        HttpResponseStatusCode = -500,
                        Content = $"Callout to to {httpCall.CalloutUrl} failed - " + e.Message
                    };
                }

                throw;
            }

            #region Optional: no stepcount
#if DEBUG || RELEASE || !DEBUG_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_STEPCOUNT
            //////////////////////////////////////
            finally
            {
                if (doneAdd && !doneSubtract)
                {
                    // set the per step in-progress count to count-1
                    await context.Entities.SignalEntityAsync(countId, MicroflowEntityKeys.Subtract);
                }
            }
            ////////////////////////////////////////////////
#endif
            #endregion
        }

        /// <summary>
        /// Calls the HttpClient activity and re-implements the HTTP 202 async-polling loop that the
        /// in-process Durable built-in CallHttpAsync used to provide.
        /// </summary>
        private static async Task<MicroflowDurableHttpResponse> CallHttpWithPolling(TaskOrchestrationContext context, MicroflowDurableHttpRequest request)
        {
            MicroflowDurableHttpResponse response = await context.CallActivityAsync<MicroflowDurableHttpResponse>(CallNames.HttpCallActivity, request);

            if (!request.AsynchronousPatternEnabled)
            {
                return response;
            }

            // async polling loop: while server returns 202 Accepted with a Location header, poll it
            while (response.StatusCode == 202 && response.Headers.TryGetValue("location", out string location) && !string.IsNullOrWhiteSpace(location))
            {
                int retryAfterSeconds = 1;
                if (response.Headers.TryGetValue("retry-after", out string retryAfter) && int.TryParse(retryAfter, out int parsed) && parsed > 0)
                {
                    retryAfterSeconds = parsed;
                }

                await context.CreateTimer(context.CurrentUtcDateTime.AddSeconds(retryAfterSeconds), System.Threading.CancellationToken.None);

                MicroflowDurableHttpRequest pollRequest = new()
                {
                    Method = "GET",
                    Uri = location,
                    TimeoutSeconds = request.TimeoutSeconds,
                    AsynchronousPatternEnabled = false
                };

                response = await context.CallActivityAsync<MicroflowDurableHttpResponse>(CallNames.HttpCallActivity, pollRequest);
            }

            return response;
        }

        private static async Task AfterCallout(TaskOrchestrationContext context, HttpCall httpCall, MicroflowDurableHttpResponse response
#if DEBUG || RELEASE || !DEBUG_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_STEPCOUNT
            , EntityInstanceId countId
#endif
            )
        {
            #region Optional: no stepcount
#if DEBUG || RELEASE || !DEBUG_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_STEPCOUNT
            //////////////////////////////////////
            // set the per step in-progress count to count-1
            await context.Entities.SignalEntityAsync(countId, MicroflowEntityKeys.Subtract);
            ////////////////////////////////////////////////
#endif
            #endregion

            // log end
            await LogMicroflowHttpData(context, response.Content, httpCall.PartitionKey, httpCall.RowKey, httpCall.RunId, false);
        }

        /// <summary>
        /// Log response
        /// </summary>
        private async static Task LogMicroflowHttpData(TaskOrchestrationContext context, string data, string workflowName, string stepNumber, string runId, bool isRequest)
        {
            await context.CallActivityAsync(
                CallNames.LogMicroflowHttpData,
                    new Microflow.Logging.BlobLogRequestInput
                    {
                        BlobName = $"{workflowName}@{stepNumber}@{runId}@{context.InstanceId}",
                        Data = data,
                        IsRequest = isRequest
                    }
            );
        }
    }
}
