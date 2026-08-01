#if DEBUG || RELEASE || !DEBUG_NO_FLOWCONTROL && !DEBUG_NO_FLOWCONTROL_SCALEGROUPS && !DEBUG_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_FLOWCONTROL && !RELEASE_NO_FLOWCONTROL_SCALEGROUPS && !RELEASE_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_STEPCOUNT
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask.Client;
using Microsoft.DurableTask.Client.Entities;
using Microsoft.DurableTask.Entities;
using static MicroflowModels.Constants;

namespace MicroflowApi
{
    public class WebHook
    {
        public string Webhook { get; set; }
        public List<int> SubStepsToRun { get; set; }
    }

    public static class FlowControlApi
    {
        private static async Task<string> ReadBody(HttpRequest req)
        {
            using StreamReader reader = new(req.Body);
            return await reader.ReadToEndAsync();
        }

        /// <summary>
        /// Get a list of sub steps that must run for a webhook, this is looked up in the webhook callback
        /// </summary>
        [Function("GetWebhookSubStepsToRun")]
        public static IActionResult GetWebhookSubStepsToRun([HttpTrigger(AuthorizationLevel.Anonymous, "get",
                                                                      Route = "StepFlowControl/{webhook}")] HttpRequest req,
                                                                      string webhook,
                                                                      [DurableClient] DurableTaskClient client)
        {
            EntityInstanceId entId = new(MicroflowEntities.StepFlowState, webhook);

            //await client.Entities.GetEntityAsync<List<int>>(entId);

            return new StatusCodeResult((int)HttpStatusCode.OK);
        }
        /// <summary>
        /// Get a list of sub steps that must run for a webhook, this is looked up in the webhook callback
        /// </summary>
        [Function("GetWebhookWithActionSubStepsToRun")]
        public static async Task<IActionResult> GetWebhookWithActionSubStepsToRun([HttpTrigger(AuthorizationLevel.Anonymous, "get",
                                                                      Route = "StepFlowControl/{webhook}/{action}")] HttpRequest req,
                                                                      [DurableClient] DurableTaskClient client)
        {
            WebHook webHook = JsonSerializer.Deserialize<WebHook>(await ReadBody(req));

            string entkey = webHook.Webhook.Replace('/', '@');

            EntityInstanceId entId = new(MicroflowEntities.StepFlowState, entkey);

            await client.Entities.SignalEntityAsync(entId, MicroflowEntityKeys.Set, webHook.SubStepsToRun);

            return new StatusCodeResult((int)HttpStatusCode.OK);
        }
        /// <summary>
        /// Get a list of sub steps that must run for a webhook, this is looked up in the webhook callback
        /// </summary>
        [Function("GetWebhookWithActionAndSubActionSubStepsToRun")]
        public static async Task<IActionResult> GetWebhookWithActionAndSubActionSubStepsToRun([HttpTrigger(AuthorizationLevel.Anonymous, "get",
                                                                      Route = "StepFlowControl/{webhook}/{action}/{subaction}")] HttpRequest req,
                                                                      [DurableClient] DurableTaskClient client)
        {
            WebHook webHook = JsonSerializer.Deserialize<WebHook>(await ReadBody(req));

            string entkey = webHook.Webhook.Replace('/', '@');

            EntityInstanceId entId = new(MicroflowEntities.StepFlowState, entkey);

            await client.Entities.SignalEntityAsync(entId, MicroflowEntityKeys.Set, webHook.SubStepsToRun);

            return new StatusCodeResult((int)HttpStatusCode.OK);
        }
        /// <summary>
        /// Save a list of sub steps that must run for a webhook, this is looked up in the webhook callback
        /// </summary>
        [Function("SaveWebhookSubStepListToRun")]
        public static async Task<IActionResult> StepFlowControl([HttpTrigger(AuthorizationLevel.Anonymous, "post",
                                                                      Route = "StepFlowControl")] HttpRequest req,
                                                                      [DurableClient] DurableTaskClient client)
        {
            WebHook webHook = JsonSerializer.Deserialize<WebHook>(await ReadBody(req));

            string entkey = webHook.Webhook.Replace('/', '@');

            EntityInstanceId entId = new(MicroflowEntities.StepFlowState, entkey);

            await client.Entities.SignalEntityAsync(entId, MicroflowEntityKeys.Set, webHook.SubStepsToRun);

            return new StatusCodeResult((int)HttpStatusCode.OK);
        }

        /// <summary>
        /// Durable entity to check and set a custom step flow
        /// </summary>
        [Function(MicroflowEntities.StepFlowState)]
        public static Task StepFlowInfo([EntityTrigger] TaskEntityDispatcher dispatcher)
            => dispatcher.DispatchAsync(operation =>
            {
                List<int> current = operation.State.GetState(typeof(List<int>)) as List<int>;
                object result = null;

                switch (operation.Name)
                {
                    case MicroflowEntityKeys.Read:
                        result = current;
                        break;
                    case MicroflowEntityKeys.Set:
                        operation.State.SetState(operation.GetInput<List<int>>());
                        break;
                    case MicroflowEntityKeys.Delete:
                        operation.State.SetState(null);
                        break;
                }

                return new ValueTask<object>(result);
            });

        /// <summary>
        /// Pause, run, or stop the workflow, cmd can be "run", "pause", or "stop"
        /// </summary>
        [Function("WorkflowControl")]
        public static async Task<IActionResult> WorkflowControl([HttpTrigger(AuthorizationLevel.Anonymous, "get",
                                                                  Route = "WorkflowControl/{cmd}/{workflowName}/{workflowVersion}")] HttpRequest req,
                                                                  [DurableClient] DurableTaskClient client, string workflowName, string cmd, string workflowVersion)
        {
            string key = string.IsNullOrWhiteSpace(workflowVersion)
                                ? workflowName
                                : $"{workflowName}@{workflowVersion}";

            if (cmd.Equals(MicroflowControlKeys.Read, StringComparison.OrdinalIgnoreCase))
            {
                EntityInstanceId projStateId = new(MicroflowStateKeys.WorkflowState, key);
                EntityMetadata<int>? stateRes = await client.Entities.GetEntityAsync<int>(projStateId);

                return new ContentResult
                {
                    Content = (stateRes is null ? 0 : stateRes.State).ToString(),
                    StatusCode = (int)HttpStatusCode.OK
                };
            }

            return await client.SetRunState(nameof(WorkflowState), key, cmd);
        }

        /// <summary>
        /// Pause, run, or stop all with the same global key, cmd can be "run", "pause", or "stop"
        /// </summary>
        [Function("GlobalControl")]
        public static async Task<IActionResult> GlobalControl([HttpTrigger(AuthorizationLevel.Anonymous, "get",
                                                                  Route = "GlobalControl/{cmd}/{globalKey}")] HttpRequest req,
                                                                  [DurableClient] DurableTaskClient client, string globalKey, string cmd)
        {
            if (cmd.Equals(MicroflowControlKeys.Read, StringComparison.OrdinalIgnoreCase))
            {
                EntityInstanceId globStateId = new(MicroflowStateKeys.GlobalState, globalKey);
                EntityMetadata<int>? stateRes = await client.Entities.GetEntityAsync<int>(globStateId);

                return new ContentResult
                {
                    Content = (stateRes is null ? 0 : stateRes.State).ToString(),
                    StatusCode = (int)HttpStatusCode.OK
                };
            }

            return await client.SetRunState(nameof(GlobalState), globalKey, cmd);
        }

        /// <summary>
        /// Durable to entity check and set if the global state
        /// </summary>
        [Function(MicroflowStateKeys.GlobalState)]
        public static Task GlobalState([EntityTrigger] TaskEntityDispatcher dispatcher)
            => dispatcher.DispatchAsync(RunState);

        /// <summary>
        /// Durable to entity check and set workflow state
        /// </summary>
        [Function(MicroflowStateKeys.WorkflowState)]
        public static Task WorkflowState([EntityTrigger] TaskEntityDispatcher dispatcher)
            => dispatcher.DispatchAsync(RunState);

        /// <summary>
        /// For workflow and global key states
        /// </summary>
        private static ValueTask<object> RunState(TaskEntityOperation operation)
        {
            int current = operation.State.GetState(typeof(int)) is int i ? i : 0;
            object result = null;

            switch (operation.Name)
            {
                case MicroflowControlKeys.Ready:
                    operation.State.SetState(MicroflowStates.Ready);
                    break;
                case MicroflowControlKeys.Pause:
                    operation.State.SetState(MicroflowStates.Paused);
                    break;
                case MicroflowControlKeys.Stop:
                    operation.State.SetState(MicroflowStates.Stopped);
                    break;
                case MicroflowControlKeys.Read:
                    result = current;
                    break;
            }

            return new ValueTask<object>(result);
        }

        /// <summary>
        /// Set the global or workflow state with the key, and the cmd can be "pause", "ready", or "stop"
        /// </summary>
        public static async Task<IActionResult> SetRunState(this DurableTaskClient client,
                                                                   string stateEntityId,
                                                                   string key,
                                                                   string cmd)
        {
            EntityInstanceId runStateId = new(stateEntityId, key);

            switch (cmd)
            {
                case MicroflowControlKeys.Pause:
                    await client.Entities.SignalEntityAsync(runStateId, MicroflowControlKeys.Pause);
                    break;
                case MicroflowControlKeys.Ready:
                    await client.Entities.SignalEntityAsync(runStateId, MicroflowControlKeys.Ready);
                    break;
                case MicroflowControlKeys.Stop:
                    await client.Entities.SignalEntityAsync(runStateId, MicroflowControlKeys.Stop);
                    break;
            }

            return new StatusCodeResult((int)HttpStatusCode.OK);
        }
    }
}
#endif