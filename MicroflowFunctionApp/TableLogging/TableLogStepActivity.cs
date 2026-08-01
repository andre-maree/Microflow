using System.Threading.Tasks;
using Microflow.Helpers;
using Microflow.MicroflowTableModels;
using Microsoft.Azure.Functions.Worker;
using static MicroflowModels.Constants;

namespace Microflow.Logging
{
    public static class BlobLogRequest
    {
        [Function(CallNames.LogStep)]
        public static async Task TableLogActivity([ActivityTrigger] LogStepEntity logEntity)
        {
            await logEntity.LogStep();
        }
    }
}
