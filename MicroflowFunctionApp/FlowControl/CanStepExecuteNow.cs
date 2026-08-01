using System;
using System.Threading.Tasks;
using Microflow.Models;
using MicroflowModels;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Entities;
using static MicroflowModels.Constants;

namespace Microflow.FlowControl
{
    public static class CanStepExecuteNow
    {
        /// <summary>
        /// Calculate if a step is ready to execute by locking and counting the completed parents
        /// </summary>
        /// <returns>Bool to indicate if this step request can be executed or not</returns>
        [Function(CallNames.CanExecuteNow)]
        public static async Task<CanExecuteResult> CanExecuteNow([OrchestrationTrigger] TaskOrchestrationContext context)
        {
            CanExecuteNowObject canExecuteNowObject = context.GetInput<CanExecuteNowObject>();
            try
            {
                EntityInstanceId countId = new(MicroflowEntities.CanExecuteNowCount,
                                                canExecuteNowObject.RunId + canExecuteNowObject.StepNumber);

                CanExecuteResult canExecuteResult = null;

                await using (await context.Entities.LockEntitiesAsync(countId))
                {
                    int parentCompletedCount = await context.Entities.CallEntityAsync<int>(countId, MicroflowEntityKeys.Read);

                    if (parentCompletedCount + 1 >= canExecuteNowObject.ParentCount)
                    {
                        // cleanup with silnalentity
                        //context.SignalEntity(countId, "delete");

                        canExecuteResult = new CanExecuteResult()
                        {
                            CanExecute = true,
                            StepNumber = canExecuteNowObject.StepNumber
                        };
                    }
                    else
                    {
                        await context.Entities.CallEntityAsync<int>(countId, MicroflowEntityKeys.Add);

                        canExecuteResult = new CanExecuteResult()
                        {
                            CanExecute = false,
                            StepNumber = canExecuteNowObject.StepNumber
                        };
                    }
                }

                if(canExecuteResult.CanExecute)
                {
                    await context.Entities.SignalEntityAsync(countId, MicroflowEntityKeys.Delete);
                }

                return canExecuteResult;
            }
            catch (Exception e)
            {
                // log to table error
                LogErrorEntity errorEntity = new(canExecuteNowObject.WorkflowName,
                                                                Convert.ToInt32(canExecuteNowObject.StepNumber),
                                                                e.Message,
                                                                canExecuteNowObject.RunId);

                await context.CallActivityAsync(CallNames.LogError, errorEntity);

                return new CanExecuteResult() 
                { 
                    CanExecute = false, 
                    StepNumber = canExecuteNowObject.StepNumber 
                };
            }
        }

        /// <summary>
        /// Durable entity to keep a count for each run and each step in the run
        /// </summary>
        [Function(MicroflowEntities.CanExecuteNowCount)]
        public static Task CanExecuteNowCounter([EntityTrigger] TaskEntityDispatcher dispatcher)
            => dispatcher.DispatchAsync(operation =>
            {
                int current = operation.State.GetState(typeof(int)) is int i ? i : 0;
                object result = null;

                switch (operation.Name)
                {
                    case MicroflowEntityKeys.Add:
                        operation.State.SetState(current + 1);
                        break;
                    case MicroflowEntityKeys.Read:
                        result = current;
                        break;
                    case MicroflowEntityKeys.Delete:
                        operation.State.SetState(null);
                        break;
                }

                return new ValueTask<object>(result);
            });
    }
}
