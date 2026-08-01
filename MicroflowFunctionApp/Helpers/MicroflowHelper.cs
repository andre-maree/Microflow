using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask.Client;
using Microsoft.DurableTask.Client.Entities;
using Microsoft.DurableTask.Entities;
using static MicroflowModels.Constants;

namespace Microflow.Helpers
{
    public static class MicroflowHelper
    {
#if DEBUG || RELEASE || !DEBUG_NO_FLOWCONTROL && !DEBUG_NO_FLOWCONTROL_SCALEGROUPS && !DEBUG_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_FLOWCONTROL && !RELEASE_NO_FLOWCONTROL_SCALEGROUPS && !RELEASE_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_STEPCOUNT
        /// <summary>
        /// Get workflow state
        /// Pause, run, or stop the workflow, cmd can be "run", "pause", or "stop"
        /// </summary>
        [Function("WorkflowControl")]
        public static async Task<IActionResult> WorkflowControl([HttpTrigger(AuthorizationLevel.Anonymous, "get",
                                                                  Route = MicroflowPath + "/WorkflowControl/{cmd}/{workflowName}/{workflowVersion}")] HttpRequest req,
                                                                  [DurableClient] DurableTaskClient client, string workflowName, string cmd, string workflowVersion)
        {
            string key = string.IsNullOrWhiteSpace(workflowVersion)
                                ? workflowName
                                : $"{workflowName}@{workflowVersion}";

            if (cmd.Equals(MicroflowControlKeys.Read, StringComparison.OrdinalIgnoreCase))
            {
                EntityInstanceId projStateId = new(MicroflowStateKeys.WorkflowState, key);
                EntityMetadata<string> stateRes = await client.Entities.GetEntityAsync<string>(projStateId);

                return new OkObjectResult(stateRes is null ? null : stateRes.State);
            }

            return await client.SetRunState(nameof(WorkflowState), key, cmd);
        }

        /// <summary>
        /// Pause, run, or stop all with the same global key, cmd can be "run", "pause", or "stop"
        /// </summary>
        [Function("GlobalControl")]
        public static async Task<IActionResult> GlobalControl([HttpTrigger(AuthorizationLevel.Anonymous, "get",
                                                                  Route = MicroflowPath + "/GlobalControl/{cmd}/{globalKey}")] HttpRequest req,
                                                                  [DurableClient] DurableTaskClient client, string globalKey, string cmd)
        {
            if (cmd.Equals(MicroflowControlKeys.Read, StringComparison.OrdinalIgnoreCase))
            {
                EntityInstanceId globStateId = new(MicroflowStateKeys.GlobalState, globalKey);
                EntityMetadata<string> stateRes = await client.Entities.GetEntityAsync<string>(globStateId);

                return new OkObjectResult(stateRes is null ? null : stateRes.State);
            }

            return await client.SetRunState(nameof(GlobalState), globalKey, cmd);
        }
#endif

        /// <summary>
        /// Durable entity check and set if the global state
        /// </summary>
        [Function(MicroflowStateKeys.GlobalState)]
        public static Task GlobalState([EntityTrigger] TaskEntityDispatcher dispatcher)
            => dispatcher.DispatchAsync(operation => operation.RunState());

        /// <summary>
        /// Durable entity check and set workflow state
        /// </summary>
        [Function(MicroflowStateKeys.WorkflowState)]
        public static Task WorkflowState([EntityTrigger] TaskEntityDispatcher dispatcher)
            => dispatcher.DispatchAsync(operation => operation.RunState());

        /// <summary>
        /// For workflow and global key states
        /// </summary>
        private static ValueTask<object> RunState(this TaskEntityOperation operation)
        {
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
                    result = operation.State.GetState(typeof(int)) is int i ? i : 0;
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

            return new OkResult();
        }
    }
}
