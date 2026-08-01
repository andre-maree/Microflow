using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Client;
using Microflow.Helpers;
using MicroflowModels;
using Azure;
using static MicroflowModels.Constants;

namespace Microflow.FlowControl
{
    /// <summary>
    /// UpsertWorkflow must be called to save workflow step meta data to table storage
    /// after this, Start can be called multiple times,
    /// if a change is made to the workflow, call UpsertWorkflow again to apply the changes
    /// </summary>
    public static class MicroflowStartFunctions
    {
        /// <summary>
        /// This is the entry point, workflow payload is in the http body
        /// </summary>
        /// <param name="instanceId">If an instanceId is passed in, it will run as a singleton, else it will run concurrently with each with a new instanceId</param>
        [Function(CallNames.MicroflowStart)]
        public static async Task<IActionResult> MicroflowStart([HttpTrigger(AuthorizationLevel.Anonymous, "get", "post", Route = MicroflowPath + "/Start/{workflowName}/{instanceId?}")]
                                                                HttpRequest req,
                                                                [DurableClient] DurableTaskClient client,
                                                                string instanceId, string workflowName)
        {
            return await client.StartWorkflow(req, instanceId, workflowName);
        }

        /// <summary>
        /// This is called from Microflow_HttpStart, it does the looping and calls the ExecuteStep sub orchestration passing in the top step
        /// </summary>
        /// <returns></returns>
        [Function(CallNames.MicroflowStartOrchestration)]
        public static async Task MicroflowStartOrchestration([OrchestrationTrigger] TaskOrchestrationContext context)
        {
            ILogger log = context.CreateReplaySafeLogger(nameof(MicroflowStartFunctions));

            // read workflowRun payload
            MicroflowRun workflowRun = context.GetInput<MicroflowRun>();

            try
            {
                Task<bool> resp = context.MicroflowCheckAndWaitForReadyToRun(workflowRun.WorkflowName);

                if (!await resp)
                {
                    return;
                }

                await context.StartMicroflow(log, workflowRun);
            }
            catch (RequestFailedException e)
            {
                // log to table workflow completed
                LogErrorEntity errorEntity = new(workflowRun.WorkflowName,
                                                                Convert.ToInt32(workflowRun.RunObject.StepNumber),
                                                                e.Message,
                                                                workflowRun.RunObject.RunId);

                await context.CallActivityAsync(CallNames.LogError, errorEntity);
            }
            catch (Exception e)
            {
                // log to table workflow completed
                LogErrorEntity errorEntity = new(workflowRun.WorkflowName,
                                                                Convert.ToInt32(workflowRun.RunObject.StepNumber),
                                                                e.Message,
                                                                workflowRun.RunObject.RunId);

                await context.CallActivityAsync(CallNames.LogError, errorEntity);
            }
        }
    }
}
