using MicroflowModels;
using MicroflowSDK;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace MicroflowTest
{
    [TestClass]
    public class Test6_PassThroughParams
    {
        [TestMethod]
        public async Task HttpGet_PassAllParams()
        {
            // create a simple workflow with parent step 1, subling children step 2 and 3, and child of 2 and 3 step 4
            // siblings steps 2 and 3 runs in parallel
            List<Step> stepsList = TestWorkflowHelper.CreateTestWorkflow_SimpleSteps();
            stepsList.RemoveRange(1, 3);
            stepsList[0].IsHttpGet = true;
            stepsList[0].SubSteps.Clear();
            stepsList[0].WebhookId = "mywebhook";
            //stepsList[3].WaitForAllParents = false;

            // create Microflow with the created workflow
            (MicroflowModels.Microflow workflow, string workflowName) microflow = TestWorkflowHelper.CreateMicroflow(stepsList, isHttpGet: true);

            // set loop to 1, how many time the workflow will execute
            int loop = 1;

            // set the global key if needed
            // the global key is needed to group related workflows and control the group
            string globalKey = Guid.NewGuid().ToString();

            // upsert Microflow json
            //string json = JsonSerializer.Serialize(microflow.workflow);
            bool successUpsert = await WorkflowManager.UpsertWorkFlow(microflow.workflow, TestWorkflowHelper.BaseUrl);

            Assert.IsTrue(successUpsert);

            // start the upserted Microflow
            HttpResponseMessage startResult = await TestWorkflowHelper.StartMicroflow(microflow, loop, globalKey);

            string instanceId = await WorkflowManager.WaitForWorkflowCompleted(startResult);

            //// CHECK RESULTS ////
            ///
            // get the steps log to check the results
            List<Microflow.MicroflowTableModels.LogStepEntity> steps = await LogReader.GetStepsLog(microflow.workflowName, instanceId);

            // get the orchestration log to check the results
            List<Microflow.MicroflowTableModels.LogOrchestrationEntity> log = await LogReader.GetOrchLog(microflow.workflowName);

            // check that the orchestraion id is logged
            Assert.IsTrue(log.FindIndex(i => i.OrchestrationId.Equals(instanceId)) >= 0);

            List<Microflow.MicroflowTableModels.LogStepEntity> sortedSteps = steps.OrderBy(e => e.EndDate).ToList();

            Assert.IsTrue(sortedSteps[0].StepNumber == 1);

            string blobHttpRosponse = await HttpBlobDataManager.GetHttpBlob(false, microflow.workflowName, sortedSteps[0].StepNumber, sortedSteps[0].RunId, sortedSteps[0].SubOrchestrationId);

            var arr = sortedSteps[0].PartitionKey.Split("__");

            // The GET callout endpoint (postman-echo.com/get) echoes the request back, so verify the
            // passed-through parameters are present in the response's "args".
            Assert.IsTrue(blobHttpRosponse.Contains($"\"WorkflowName\":\"{microflow.workflowName}\""));
            Assert.IsTrue(blobHttpRosponse.Contains($"\"MainOrchestrationId\":\"{arr[1]}\""));
            Assert.IsTrue(blobHttpRosponse.Contains($"\"SubOrchestrationId\":\"{sortedSteps[0].SubOrchestrationId}\""));
            Assert.IsTrue(blobHttpRosponse.Contains($"\"RunId\":\"{sortedSteps[0].RunId}\""));
            Assert.IsTrue(blobHttpRosponse.Contains($"\"GlobalKey\":\"{sortedSteps[0].GlobalKey}\""));

            var s = $"{TestWorkflowHelper.CalloutGETUrl}?WorkflowName={microflow.workflowName}&MainOrchestrationId={arr[1]}&SubOrchestrationId={sortedSteps[0].SubOrchestrationId}&WebhookId=<WebhookId>&RunId={sortedSteps[0].RunId}&StepNumber=1&GlobalKey={sortedSteps[0].GlobalKey}&StepId={stepsList[0].StepId}";

            Assert.IsTrue(s.Equals(sortedSteps[0].CalloutUrl));
        }

        [TestMethod]
        public async Task HttpPost_PassAllParams()
        {
            // create a simple workflow with parent step 1, subling children step 2 and 3, and child of 2 and 3 step 4
            // siblings steps 2 and 3 runs in parallel
            List<Step> stepsList = TestWorkflowHelper.CreateTestWorkflow_SimpleSteps();
            stepsList.RemoveRange(1, 3);
            stepsList[0].IsHttpGet = false;
            stepsList[0].SubSteps.Clear();
            stepsList[0].WebhookId = "mywebhook";
            //stepsList[3].WaitForAllParents = false;

            // create Microflow with the created workflow
            (MicroflowModels.Microflow workflow, string workflowName) microflow = TestWorkflowHelper.CreateMicroflow(stepsList, isHttpGet: false);

            // set loop to 1, how many time the workflow will execute
            int loop = 1;

            // set the global key if needed
            // the global key is needed to group related workflows and control the group
            string globalKey = Guid.NewGuid().ToString();

            // upsert Microflow json
            //string json = JsonSerializer.Serialize(microflow.workflow);
            bool successUpsert = await WorkflowManager.UpsertWorkFlow(microflow.workflow, TestWorkflowHelper.BaseUrl);

            Assert.IsTrue(successUpsert);

            string input = "hello echo";

            // start the upserted Microflow
            HttpResponseMessage startResult = await TestWorkflowHelper.StartMicroflow(microflow, loop, globalKey, input);

            string instanceId = await WorkflowManager.WaitForWorkflowCompleted(startResult);

            //// CHECK RESULTS ////
            ///
            // get the steps log to check the results
            List<Microflow.MicroflowTableModels.LogStepEntity> steps = await LogReader.GetStepsLog(microflow.workflowName, instanceId);

            // get the orchestration log to check the results
            List<Microflow.MicroflowTableModels.LogOrchestrationEntity> log = await LogReader.GetOrchLog(microflow.workflowName);

            // check that the orchestraion id is logged
            Assert.IsTrue(log.FindIndex(i => i.OrchestrationId.Equals(instanceId)) >= 0);

            List<Microflow.MicroflowTableModels.LogStepEntity> sortedSteps = steps.OrderBy(e => e.EndDate).ToList();

            Assert.IsTrue(sortedSteps[0].StepNumber == 1);

            var arr = sortedSteps[0].PartitionKey.Split("__");

            var blobHttpRosponseTask = HttpBlobDataManager.GetHttpBlob(false, microflow.workflowName, sortedSteps[0].StepNumber, sortedSteps[0].RunId, sortedSteps[0].SubOrchestrationId);
            var blobHttpRequestTask = HttpBlobDataManager.GetHttpBlob(true, microflow.workflowName, sortedSteps[0].StepNumber, sortedSteps[0].RunId, sortedSteps[0].SubOrchestrationId);

            await Task.WhenAll(blobHttpRequestTask, blobHttpRosponseTask);

            var blobHttpRequest = blobHttpRequestTask.Result;
            var blobHttpRosponse = blobHttpRosponseTask.Result;

            Assert.IsTrue(blobHttpRequest.Equals("{\"WorkflowName\":\""
                + microflow.workflowName
                + "\",\"MainOrchestrationId\":\""
                + arr[1]
                + "\",\"SubOrchestrationId\":\""
                + sortedSteps[0].SubOrchestrationId
                + "\",\"Webhook\":null,"
                + "\"RunId\":\""
                + sortedSteps[0].RunId
                + "\",\"StepNumber\":1,\"StepId\":\"myStep 1\",\"GlobalKey\":\""
                + sortedSteps[0].GlobalKey
                + "\",\"PostData\":\""
                + input
                + "\"}"));
            
            // The POST callout endpoint (postman-echo.com/post) echoes the request back, so verify the
            // posted request body (blobHttpRequest) is present in the response.
            Assert.IsTrue(blobHttpRosponse.Contains(blobHttpRequest));

            // Microflow will not replace the querystring with meta data if it is a post
            //Assert.IsTrue(sortedSteps[0].CalloutUrl.Equals("https://reqbin.com/echo/post/json"));
        }
    }
}