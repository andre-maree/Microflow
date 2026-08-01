#if DEBUG || RELEASE || !DEBUG_NO_UPSERT && !DEBUG_NO_UPSERT_FLOWCONTROL && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !DEBUG_NO_UPSERT_SCALEGROUPS && !DEBUG_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_STEPCOUNT && !RELEASE_NO_UPSERT && !RELEASE_NO_UPSERT_FLOWCONTROL && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_STEPCOUNT && !RELEASE_NO_UPSERT_SCALEGROUPS && !RELEASE_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_STEPCOUN
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.IO;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask.Client;
using MicroflowShared;
using Microflow.Helpers;

namespace MicroflowApi
{
    public class WorkflowSplitCode
    {
        /// <summary>
        /// Inserts a workflow and starts it - skips workflow and global states, deletes, workflow save, create tables
        /// This will update the entire entity, so if its not the same steps then an unexpacted issue can occur
        /// </summary>
        [Function("QuickInsertAndStartWorkflow")]
        public static async Task<IActionResult> QuickInsertAndStartWorkflow([HttpTrigger(AuthorizationLevel.Anonymous, "post",
                                                                  Route = MicroflowModels.Constants.MicroflowPath + "/QuickInsertAndStartWorkflow/{workflowNameVersion}/{instanceId?}/{globalKey?}")] HttpRequest req,
                                                                  [DurableClient] DurableTaskClient client, string workflowNameVersion, string instanceId, string globalKey)
        {
            string body;
            using (StreamReader reader = new(req.Body))
            {
                body = await reader.ReadToEndAsync();
            }

            await client.QuickInsert(body, globalKey);

            return await client.StartWorkflow(req, instanceId, workflowNameVersion);
        }

        /// <summary>
        /// This must be called at least once before a workflow runs,
        /// this is to prevent multiple concurrent instances from writing step data at workflow run,
        /// call UpsertWorkflow when something changed in the workflow, but do not always call this when concurrent multiple workflows
        /// </summary>
        [Function("UpsertWorkflow")]
        public static async Task<IActionResult> UpsertWorkflow([HttpTrigger(AuthorizationLevel.Anonymous, "post",
                                                                  Route = MicroflowModels.Constants.MicroflowPath + "/UpsertWorkflow/{globalKey?}")] HttpRequest req,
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
        public static async Task<string> GetWorkflowJson([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = MicroflowModels.Constants.MicroflowPath + "/GetWorkflow/{workflowName}")] HttpRequest req,
                                                           string workflowName)
        {
            return await WorkflowHelper.GetWorkflowJson(workflowName);
        }
    }
}
#endif
