using System.Threading.Tasks;
using MicroflowModels;
using MicroflowModels.Helpers;
using Microsoft.Azure.Functions.Worker;
using static MicroflowModels.Constants;

namespace Microflow.Logging
{
    public static class TableLogginActivity
    {
        [Function(CallNames.LogError)]
        public static async Task LogError([ActivityTrigger] LogErrorEntity logEntity)
        {
            await TableHelper.LogError(logEntity);
        }
    }
}
