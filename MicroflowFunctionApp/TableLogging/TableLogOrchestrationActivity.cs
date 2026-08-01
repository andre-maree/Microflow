using System.Threading.Tasks;
using Microflow.Helpers;
using Microflow.MicroflowTableModels;
using Microsoft.Azure.Functions.Worker;
using static MicroflowModels.Constants;

namespace Microflow.Logging
{
    public static class TableLogOrchestrationActivity
    {
        [Function(CallNames.LogOrchestration)]
        public static async Task TableLogOrchestration([ActivityTrigger] LogOrchestrationEntity logEntity)
        {
            await logEntity.LogOrchestration();
        }
    }
}
