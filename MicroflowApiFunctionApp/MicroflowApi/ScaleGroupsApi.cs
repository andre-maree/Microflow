#if DEBUG || RELEASE || !DEBUG_NO_FLOWCONTROL_SCALEGROUPS && !DEBUG_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_SCALEGROUPS && !DEBUG_NO_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_SCALEGROUPS && !DEBUG_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_SCALEGROUPS && !RELEASE_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_SCALEGROUPS && !RELEASE_NO_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_SCALEGROUPS && !RELEASE_NO_UPSERT_SCALEGROUPS_STEPCOUNT
using MicroflowModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Client;
using Microsoft.DurableTask.Client.Entities;
using Microsoft.DurableTask.Entities;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using static MicroflowModels.Constants;

namespace MicroflowApi
{
    public class ScaleGroupsApi
    {
        /// <summary>
        /// Get max instance count for scale group
        /// </summary>
        [Function("Get" + ScaleGroupCalls.ScaleGroup)]
        public static async Task<IActionResult> GetScaleGroup([HttpTrigger(AuthorizationLevel.Anonymous, "get",
                                                                  Route = "ScaleGroup/{scaleGroupId}")] HttpRequest req,
                                                                  [DurableClient] DurableTaskClient client, string scaleGroupId)
        {
            Dictionary<string, ScaleGroupState> result = new();

            EntityQuery query = new()
            {
                InstanceIdStartsWith = ScaleGroupCalls.ScaleGroupMaxConcurrentInstanceCount,
                IncludeState = true
            };

            await foreach (EntityMetadata<ScaleGroupState> rr in client.Entities.GetAllEntitiesAsync<ScaleGroupState>(query))
            {
                if (string.IsNullOrWhiteSpace(scaleGroupId) || rr.Id.Key.Equals(scaleGroupId))
                {
                    result.Add(rr.Id.Key, rr.State);
                }
            }

            return new ContentResult
            {
                Content = JsonConvert.SerializeObject(result),
                StatusCode = (int)HttpStatusCode.OK,
                ContentType = "application/json"
            };
        }

        /// <summary>
        /// Set the max instance count for scale group, default to wait for 5 seconds
        /// </summary>
        [Function("Set" + ScaleGroupCalls.ScaleGroup)]
        public static async Task<IActionResult> ScaleGroup([HttpTrigger(AuthorizationLevel.Anonymous, "post",
                                                                  Route = "ScaleGroup/{scaleGroupId}/{maxWaitSeconds:int?}")] HttpRequest req,
                                                                  [DurableClient] DurableTaskClient client, string scaleGroupId, int? maxWaitSeconds)
        {
            string body;
            using (StreamReader reader = new(req.Body))
            {
                body = await reader.ReadToEndAsync();
            }

            ScaleGroupState state = JsonConvert.DeserializeObject<ScaleGroupState>(body);

            string instanceId = await client.ScheduleNewOrchestrationInstanceAsync("SetScaleGroupMaxConcurrentCount", new ScaleGroupOrchestrationInput(scaleGroupId, state));

            using CancellationTokenSource cts = new(TimeSpan.FromSeconds(maxWaitSeconds is null ? 5 : maxWaitSeconds.Value));

            try
            {
                await client.WaitForInstanceCompletionAsync(instanceId, cts.Token);
            }
            catch (OperationCanceledException)
            {
            }

            return new OkObjectResult(instanceId);
        }

        /// <summary>
        /// Set the scale group max concurrent instance count orchestration
        /// </summary>
        /// <returns></returns>
        [Function("SetScaleGroupMaxConcurrentCount")]
        public static async Task SetScaleGroupMaxOrchestration([OrchestrationTrigger] TaskOrchestrationContext context)
        {
            ScaleGroupOrchestrationInput input = context.GetInput<ScaleGroupOrchestrationInput>();

            EntityInstanceId scaleGroupCountId = new(ScaleGroupCalls.ScaleGroupMaxConcurrentInstanceCount, input.ScaleGroupId);

            await context.Entities.CallEntityAsync(scaleGroupCountId, MicroflowEntityKeys.Set, input.State);
        }

        /// <summary>
        /// Serializable input for the SetScaleGroupMaxConcurrentCount orchestration.
        /// A DTO is used instead of a ValueTuple because the isolated-worker System.Text.Json
        /// serializer does not serialize ValueTuple fields, causing null values on deserialization.
        /// </summary>
        public class ScaleGroupOrchestrationInput
        {
            public ScaleGroupOrchestrationInput()
            {
            }

            public ScaleGroupOrchestrationInput(string scaleGroupId, ScaleGroupState state)
            {
                ScaleGroupId = scaleGroupId;
                State = state;
            }

            public string ScaleGroupId { get; set; }

            public ScaleGroupState State { get; set; }
        }
    }
}
#endif