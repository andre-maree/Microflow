using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Microflow.Helpers;
using MicroflowModels;
using MicroflowModels.Helpers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Client;
using Microsoft.Extensions.Logging;
using static MicroflowModels.Constants;

namespace Microflow.Api.Step
{
    public static class MicroflowStepApi
    {
        /// <summary>
        /// Run specified steps in a workflow
        /// </summary>
        [Function(CallNames.RunFromSteps)]
        public static async Task<IActionResult> RunFromStep([HttpTrigger(AuthorizationLevel.Anonymous, "post",
                                                                      Route = MicroflowPath + "/RunFromSteps/{workflowName}/{globalKey?}")] HttpRequest req,
                                                                      [DurableClient] DurableTaskClient client,
                                                                      string workflowName, string globalKey)
        {
            string body;
            using (StreamReader reader = new(req.Body))
            {
                body = await reader.ReadToEndAsync();
            }

            List<int> steps = JsonSerializer.Deserialize<List<int>>(body);

            MicroflowRun workflowRun = new()
            {
                OrchestratorInstanceId = Guid.NewGuid().ToString(),
                WorkflowName = workflowName,
                RunObject = new()
                {
                    RunId = Guid.NewGuid().ToString()
                }
            };

            if (string.IsNullOrWhiteSpace(globalKey))
            {
                workflowRun.RunObject.GlobalKey = Guid.NewGuid().ToString();
            }
            else
            {
                workflowRun.RunObject.GlobalKey = globalKey;
            }

            await client.ScheduleNewOrchestrationInstanceAsync(
                CallNames.RunFromStepsOrchestrator,
                new RunFromStepsInput(workflowRun, steps),
                new StartOrchestrationOptions(workflowRun.OrchestratorInstanceId));

            return new OkObjectResult(workflowRun.OrchestratorInstanceId);
        }


        /// <summary>
        /// Start a new workflow run
        /// </summary>
        /// <returns></returns>
        [Function(CallNames.RunFromStepsOrchestrator)]
        public static async Task StartFromSteps([OrchestrationTrigger] TaskOrchestrationContext context)
        {
            RunFromStepsInput input = context.GetInput<RunFromStepsInput>();
            MicroflowRun workflowRun = input.WorkflowRun;
            List<int> steps = input.Steps;

            var slog = context.CreateReplaySafeLogger(nameof(MicroflowStepApi));

            // log start
            string logRowKey = TableHelper.GetTableLogRowKeyDescendingByDate(context.CurrentUtcDateTime, $"_{workflowRun.OrchestratorInstanceId}_RunFromSteps");

            //log.LogInformation($"Started orchestration with ID = '{context.InstanceId}', workflow = '{workflowRun.WorkflowName}'");

            await context.LogOrchestrationStartAsync(workflowRun, logRowKey);

            slog.LogCritical($"Started Run ID {workflowRun.RunObject.RunId}...");

            List<Task> tasks = new();

            foreach(int stepNumber in steps)
            {
                workflowRun.RunObject.StepNumber = stepNumber.ToString();

                tasks.Add(context.CallSubOrchestratorAsync(CallNames.ExecuteStep, workflowRun));
            }

            await Task.WhenAll(tasks);

            // log to table workflow completed
            Task logTask = context.LogOrchestrationEnd(workflowRun, logRowKey);

            context.SetMicroflowStateReady(workflowRun);

            await logTask;

            slog.LogCritical($"Run ID {workflowRun.RunObject.RunId} completed successfully..."); 
            slog.LogWarning($"Workflow run {workflowRun.WorkflowName} completed successfully...");
            slog.LogWarning("<<<<<<<<<<<<<<<<<<<<<<<<<-----> !!! A GREAT SUCCESS  !!! <----->>>>>>>>>>>>>>>>>>>>>>>>>");
            // done
        }

        /// <summary>
        /// Get a Microflow step config
        /// </summary>
        [Function("GetStep")]
        public static async Task<IActionResult> GetMicroflowStep([HttpTrigger(AuthorizationLevel.Anonymous, "get",
                                                                      Route = MicroflowPath + "/GetStep/{workflowName}/{stepNumber}")] HttpRequest req,
                                                                      string workflowName, string stepNumber)
        {
            HttpCallWithRetries step = await new MicroflowRun()
            {
                WorkflowName = workflowName,
                RunObject = new RunObject()
                {
                    StepNumber = stepNumber
                }
            }.GetStep();

            return new OkObjectResult(JsonSerializer.Serialize(step));
        }

        /// <summary>
        /// Upsert a complete Microflow step config
        /// </summary>
        [Function("UpsertStep")]
        public static async Task<IActionResult> UpsertMicroflowStep([HttpTrigger(AuthorizationLevel.Anonymous, "put",
                                                                      Route = MicroflowPath + "/UpsertStep")] HttpRequest req)
        {
            string body;
            using (StreamReader reader = new(req.Body))
            {
                body = await reader.ReadToEndAsync();
            }

            HttpCallWithRetries step = JsonSerializer.Deserialize<HttpCallWithRetries>(body);

            await step.UpsertStep();

            return new OkResult();
        }

        /// <summary>
        /// Update Microflow step config properties
        /// </summary>
        [Function("SetStepProperties")]
        public static async Task<IActionResult> SetMicroflowStepProperties([HttpTrigger(AuthorizationLevel.Anonymous, "put",
                                                                      Route = MicroflowPath + "/SetStepProperties/{workflowName}/{stepNumber}")] HttpRequest req,
                                                                      string workflowName, string stepNumber)
        {
            string body;
            using (StreamReader reader = new(req.Body))
            {
                body = await reader.ReadToEndAsync();
            }

            List<KeyValuePair<string, object>> kvpList = JsonSerializer.Deserialize<List<KeyValuePair<string, object>>>(body);

            Type t = typeof(HttpCallWithRetries);

            HttpCallWithRetries step = await new MicroflowRun()
            {
                WorkflowName = workflowName,
                RunObject = new RunObject()
                {
                    StepNumber = stepNumber
                }
            }.GetStep();

            foreach (KeyValuePair<string, object> kvp in kvpList)
            {
                System.Reflection.PropertyInfo prop = t.GetProperty(kvp.Key);

                if (prop.PropertyType == typeof(int))
                {
                    prop.SetValue(step, Convert.ToInt32(kvp.Value));
                }
                else if (prop.PropertyType == typeof(bool))
                {
                    prop.SetValue(step, Convert.ToBoolean(kvp.Value));
                }
                else
                {
                    prop.SetValue(step, kvp.Value.ToString());
                }
            }

            await step.UpsertStep();

            return new OkResult();
        }

        /// <summary>
        /// Serializable input for the RunFromStepsOrchestrator orchestration.
        /// A DTO is used instead of a ValueTuple because the isolated-worker System.Text.Json
        /// serializer does not serialize ValueTuple fields, causing null values on deserialization.
        /// </summary>
        public class RunFromStepsInput
        {
            public RunFromStepsInput()
            {
            }

            public RunFromStepsInput(MicroflowRun workflowRun, List<int> steps)
            {
                WorkflowRun = workflowRun;
                Steps = steps;
            }

            public MicroflowRun WorkflowRun { get; set; }

            public List<int> Steps { get; set; }
        }
    }
}
