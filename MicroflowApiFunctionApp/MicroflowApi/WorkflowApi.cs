#if DEBUG || RELEASE || !DEBUG_NO_UPSERT && !DEBUG_NO_UPSERT_FLOWCONTROL && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_UPSERT_SCALEGROUPS && !DEBUG_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_STEPCOUNT && !RELEASE_NO_UPSERT && !RELEASE_NO_UPSERT_FLOWCONTROL && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_UPSERT_SCALEGROUPS && !RELEASE_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_STEPCOUNT
using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using MicroflowShared;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask.Client;

namespace MicroflowApi
{
    public static class WorkflowApi
    {
        /// <summary>
        /// Delete orchestration history
        /// </summary>
        /// <param name="workflowName"></param>
        [Function("PurgeInstanceHistory")]
        public static async Task<IActionResult> PurgeInstanceHistory([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "PurgeInstanceHistory/{workflowName?}")]
                                                                HttpRequest req,
                                                                [DurableClient] DurableTaskClient client,
                                                                string workflowName)
        {
            try
            {
                await client.PurgeAllInstancesAsync(new PurgeInstancesFilter());

                return new StatusCodeResult((int)HttpStatusCode.OK);
            }
            catch (Exception e)
            {
                return new ContentResult
                {
                    Content = e.Message,
                    StatusCode = (int)HttpStatusCode.InternalServerError
                };
            }
        }

        /// <summary>
        /// This must be called at least once before a workflow runs,
        /// this is to prevent multiple concurrent instances from writing step data at workflow run,
        /// call UpsertWorkflow when something changed in the workflow, but do not always call this when concurrent multiple workflows
        /// </summary>
        [Function("UpsertWorkflow")]
        public static async Task<IActionResult> UpsertWorkflow([HttpTrigger(AuthorizationLevel.Anonymous, "post",
                                                                  Route = "UpsertWorkflow/{globalKey?}")] HttpRequest req,
                                                                  [DurableClient] DurableTaskClient client, string globalKey)
        {
            string body;
            using (StreamReader reader = new(req.Body))
            {
                body = await reader.ReadToEndAsync();
            }

            System.Net.Http.HttpResponseMessage response = await client.UpsertWorkflow(body, globalKey);

            return new ContentResult
            {
                Content = response.Content == null ? null : await response.Content.ReadAsStringAsync(),
                StatusCode = (int)response.StatusCode
            };
        }


        /// <summary>
        /// Returns the workflow Json that was saved with UpsertWorkflow
        /// </summary>
        [Function("GetWorkflow")]
        public static async Task<string> GetWorkflowJson([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "GetWorkflow/{workflowName}")] HttpRequest req,
                                                           string workflowName)
        {
            return await WorkflowHelper.GetWorkflowJson(workflowName);
        }
    }
}
#endif