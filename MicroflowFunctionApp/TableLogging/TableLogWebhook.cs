using System.Threading.Tasks;
using Microflow.Helpers;
using Microflow.MicroflowTableModels;
using Microsoft.Azure.Functions.Worker;
using static MicroflowModels.Constants;

namespace Microflow.Logging
{
    public static class TableLogWebhook
    {
        [Function(CallNames.LogWebhook)]
        public static async Task TableLogWebhookActivity([ActivityTrigger] LogWebhookEntity logEntity)
        {
            await logEntity.LogWebhook();
        }
    }
}
