using Azure;
using MicroflowModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Client;
using System;
using System.Collections.Specialized;
using static MicroflowModels.Constants;
using System.Net.Http;
using System.IO;
using System.Threading.Tasks;

namespace Microflow.Helpers
{
    public static class MicroflowStartupHelper
    {
        public static async Task<IActionResult> StartWorkflow(this DurableTaskClient client, HttpRequest req, string instanceId, string workflowNameVersion)
        {
            try
            {
                MicroflowRun workflowRun = MicroflowWorkflowHelper.CreateMicroflowRun(req, ref instanceId, workflowNameVersion);

                if (HttpMethods.IsPost(req.Method))
                {
                    string content;
                    using (StreamReader reader = new(req.Body))
                    {
                        content = await reader.ReadToEndAsync();
                    }

                    if(!string.IsNullOrEmpty(content))
                    {
                        workflowRun.RunObject.MicroflowStepResponseData = new()
                        {
                            Content = content
                        };
                    }
                }

                // start
                await client.ScheduleNewOrchestrationInstanceAsync(
                    CallNames.MicroflowStartOrchestration,
                    workflowRun,
                    new StartOrchestrationOptions(instanceId));

                return new OkObjectResult(instanceId);
            }
            catch (RequestFailedException ex)
            {
                return new ObjectResult(ex.Message + " - workflow in error state, call 'UpsertWorkflow' at least once before running a workflow.")
                {
                    StatusCode = 500
                };
            }
            catch (Exception e)
            {
                return new ObjectResult(e.Message)
                {
                    StatusCode = 500
                };
            }
        }

        /// <summary>
        /// Create a new workflowRun for stratup, set GlobalKey
        /// </summary>
        public static MicroflowRun CreateStartupRun(NameValueCollection data,
                                                         ref string instanceId,
                                                         string workflowName)
        {
            var input = new
            {
                Loop = Convert.ToInt32(data["loop"]),
                GlobalKey = data["globalkey"]
            };

            // create a workflow run
            MicroflowRun workflowRun = new()
            {
                WorkflowName = workflowName,
                Loop = input.Loop != 0
                ? input.Loop
                : 1
            };

            // create a new run object
            RunObject runObj = new();
            workflowRun.RunObject = runObj;

            // instanceId is set/singleton
            if (!string.IsNullOrWhiteSpace(instanceId))
            {
                // globalKey is set
                if (!string.IsNullOrWhiteSpace(input.GlobalKey))
                {
                    runObj.GlobalKey = input.GlobalKey;
                }
                else
                {
                    runObj.GlobalKey = Guid.NewGuid().ToString();
                }
            }
            // instanceId is not set/multiple concurrent instances
            else
            {
                instanceId = Guid.NewGuid().ToString();
                // globalKey is set
                if (!string.IsNullOrWhiteSpace(input.GlobalKey))
                {
                    runObj.GlobalKey = input.GlobalKey;
                }
                else
                {
                    runObj.GlobalKey = instanceId;
                }
            }

            //workflowRun.RunObject.StepNumber = "-1";
            workflowRun.OrchestratorInstanceId = instanceId;

            return workflowRun;
        }
    }
}
