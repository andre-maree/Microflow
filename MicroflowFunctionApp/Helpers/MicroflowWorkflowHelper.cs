using System;
using System.Collections.Specialized;
using MicroflowModels;
using Microsoft.AspNetCore.Http;
using Microsoft.DurableTask;
using static MicroflowModels.Constants;

namespace Microflow.Helpers
{
    public static class MicroflowWorkflowHelper
    {
        public static MicroflowRun CreateMicroflowRun(HttpRequest req, ref string instanceId, string workflowName)
        {
            NameValueCollection data = new();
            foreach (var kvp in req.Query)
            {
                data.Add(kvp.Key, kvp.Value.ToString());
            }

            return MicroflowStartupHelper.CreateStartupRun(data, ref instanceId, workflowName);
        }

        public static TaskRetryOptions GetRetryOptions(this IHttpCallWithRetries httpCallWithRetries)
        {
            RetryPolicy policy = new(
                maxNumberOfAttempts: httpCallWithRetries.RetryMaxRetries + 1,
                firstRetryInterval: TimeSpan.FromSeconds(httpCallWithRetries.RetryDelaySeconds),
                backoffCoefficient: httpCallWithRetries.RetryBackoffCoefficient,
                maxRetryInterval: TimeSpan.FromSeconds(httpCallWithRetries.RetryMaxDelaySeconds),
                retryTimeout: TimeSpan.FromSeconds(httpCallWithRetries.RetryTimeoutSeconds));

            return new TaskRetryOptions(policy);
        }

        /// <summary>
        /// Work out what the global key is for this call
        /// </summary>
        public static void CalculateGlobalKey(this HttpCall httpCall)
        {
            // check if it is call to Microflow
            if (httpCall.CalloutUrl.StartsWith($"{CallNames.BaseUrl}start/"))
            {
                // parse query string
                NameValueCollection data = System.Web.HttpUtility.ParseQueryString(new Uri(httpCall.CalloutUrl).Query);
                // if there is query string data
                if (data.Count > 0)
                {
                    // check if there is a global key (maybe if it is an assigned key)
                    if (string.IsNullOrEmpty(data.Get("globalkey")))
                    {
                        httpCall.CalloutUrl += $"&globalkey={httpCall.GlobalKey}";
                    }
                }
                else
                {
                    httpCall.CalloutUrl += $"?globalkey={httpCall.GlobalKey}";
                }
            }
        }
    }
}
