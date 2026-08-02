using System.Net;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask.Client;
using MicroflowModels.Helpers;
using MicroflowModels;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Linq;

namespace Microflow.Webhooks
{
    /// <summary>
    /// This is a generic webhooks implementation with /webhooks/{webhookId}/{action}
    /// Substeps to execute can be set with the step`s WebhookSubStepsMapping property, accociated to the action
    /// </summary>
    public static class Webhooks
    {
        ///// <summary>
        ///// For a webhook defined as {webhookId}/{action}
        ///// </summary>
        [Function("Webhook")]
        public static async Task<IActionResult> WebhookWithAction(
        [HttpTrigger(AuthorizationLevel.Function, "get", "post",
        Route = Constants.MicroflowPath + "/Webhooks/{webhookId}/{action?}")] HttpRequest req,
        [DurableClient] DurableTaskClient orchClient,
        string webhookId, string action)
            => await orchClient.ProcessWebhook(webhookId, action, new Uri(req.GetDisplayUrl()));

        private static async Task<IActionResult> ProcessWebhook(this DurableTaskClient client,
                                                                        string webhookId,
                                                                        string action,
                                                                        Uri location)
        {
            Webhook webhook = await TableHelper.GetWebhook(webhookId);

            if (webhook == null)
            {
                return new StatusCodeResult((int)HttpStatusCode.NotFound);
            }

            // the WebhookOrchestrator sub-orchestration runs with this instance id and waits
            // for an external event named after its own instance id (see WebhookOrchestrator)
            string webhookInstanceId = "callout" + webhookId;

            try
            {
                // no action
                if (string.IsNullOrWhiteSpace(action))
                {
                    if (!string.IsNullOrWhiteSpace(webhook.WebhookSubStepsMapping))
                    {
                        return new StatusCodeResult((int)HttpStatusCode.NotFound);
                    }

                    await client.RaiseEventAsync(webhookInstanceId, webhookInstanceId, new MicroflowHttpResponse()
                    {
                        Success = true,
                        HttpResponseStatusCode = 200
                    });

                    return new StatusCodeResult((int)HttpStatusCode.OK);
                }

                // with action
                if (string.IsNullOrWhiteSpace(webhook.WebhookSubStepsMapping))
                {
                    return new StatusCodeResult((int)HttpStatusCode.NotFound);
                }

                List<SubStepsMappingForActions> webhookSubStepsMapping = JsonSerializer.Deserialize<List<SubStepsMappingForActions>>(webhook.WebhookSubStepsMapping);

                SubStepsMappingForActions hook = webhookSubStepsMapping.FirstOrDefault(h => h.WebhookAction.Equals(action, StringComparison.OrdinalIgnoreCase));

                MicroflowHttpResponse webhookResult;

                if (hook != null)
                {
                    webhookResult = new()
                    {
                        Success = true,
                        HttpResponseStatusCode = 200,
                        SubStepsToRun = hook.SubStepsToRunForAction,
                        Action = action
                    };
                }
                else
                {
                    return new StatusCodeResult((int)HttpStatusCode.NotFound);
                }

                await client.RaiseEventAsync(webhookInstanceId, webhookInstanceId, webhookResult);

                return new StatusCodeResult((int)HttpStatusCode.OK);
            }
            catch (ArgumentException)
            {
                try
                {
                    OrchestrationMetadata statusCheck = await client.GetInstanceAsync(webhookInstanceId);

                    if (statusCheck == null)
                    {
                        return new StatusCodeResult((int)HttpStatusCode.NotFound);
                    }

                    // unliky but possible that the event have not yet been created
                    return new StatusCodeResult((int)HttpStatusCode.Accepted);
                }
                catch
                {
                    return new StatusCodeResult((int)HttpStatusCode.InternalServerError);
                }
            }
            catch
            {
                return new StatusCodeResult((int)HttpStatusCode.InternalServerError);
            }
        }
    }
}
