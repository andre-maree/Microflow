#if DEBUG || RELEASE || !DEBUG_NO_FLOWCONTROL_SCALEGROUPS && !DEBUG_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_SCALEGROUPS && !DEBUG_NO_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS && !DEBUG_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !DEBUG_NO_UPSERT_SCALEGROUPS && !DEBUG_NO_UPSERT_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_FLOWCONTROL_SCALEGROUPS && !RELEASE_NO_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_SCALEGROUPS && !RELEASE_NO_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS && !RELEASE_NO_UPSERT_FLOWCONTROL_SCALEGROUPS_STEPCOUNT && !RELEASE_NO_UPSERT_SCALEGROUPS && !RELEASE_NO_UPSERT_SCALEGROUPS_STEPCOUNT
using System;
using System.Threading;
using System.Threading.Tasks;
using Microflow.Models;
using MicroflowModels;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Entities;
using static MicroflowModels.Constants;

namespace Microflow.FlowControl
{
    /// <summary>
    /// Check if the step can execute taking into account the max concurrent steps in the scale group
    /// </summary>
    public static class CanStepExecuteNowForScalingGroup
    {
        [Function(ScaleGroupCalls.CanExecuteNowInScaleGroup)]
        public static async Task CheckMaxScaleCountForGroup([OrchestrationTrigger] TaskOrchestrationContext context)
        {
            CanExecuteNowObject canExecuteNowObject = context.GetInput<CanExecuteNowObject>();
            EntityInstanceId countId = new(ScaleGroupCalls.CanExecuteNowInScaleGroupCount, canExecuteNowObject.ScaleGroupId);

            EntityInstanceId scaleGroupCountId = new(ScaleGroupCalls.ScaleGroupMaxConcurrentInstanceCount, canExecuteNowObject.ScaleGroupId);
            ScaleGroupState scaleGroupState = await context.Entities.CallEntityAsync<ScaleGroupState>(scaleGroupCountId, MicroflowControlKeys.Read);

            if (scaleGroupState.ScaleGroupMaxConcurrentInstanceCount == 0)
            {
                return;
            }

            await using (await context.Entities.LockEntitiesAsync(countId))
            {
                int scaleGroupInProcessCount = await context.Entities.CallEntityAsync<int>(countId, MicroflowEntityKeys.Read);

                if (scaleGroupInProcessCount < scaleGroupState.ScaleGroupMaxConcurrentInstanceCount)
                {
                    await context.Entities.CallEntityAsync(countId, MicroflowEntityKeys.Add);

                    return;
                }
            }

            DateTime endDate = context.CurrentUtcDateTime.AddHours(scaleGroupState.PollingMaxHours);
            // start interval seconds
            int count = scaleGroupState.PollingIntervalSeconds;
            // max interval seconds
            int max = scaleGroupState.PollingIntervalMaxSeconds;

            using (CancellationTokenSource cts = new())
            {
                try
                {
                    while (context.CurrentUtcDateTime < endDate)
                    {
                        DateTime deadline = context.CurrentUtcDateTime.Add(TimeSpan.FromSeconds(count < max ? count : max));
                        await context.CreateTimer(deadline, cts.Token);
                        count++;

                        await using (await context.Entities.LockEntitiesAsync(countId))
                        {
                            int scaleGroupInProcessCount = await context.Entities.CallEntityAsync<int>(countId, MicroflowEntityKeys.Read);

                            if (scaleGroupInProcessCount < scaleGroupState.ScaleGroupMaxConcurrentInstanceCount)
                            {
                                await context.Entities.CallEntityAsync<int>(countId, MicroflowEntityKeys.Add);

                                return;
                            }
                        }
                    }
                }
                catch (TaskCanceledException tex)
                {
                    // log to table error
                    LogErrorEntity errorEntity = new(canExecuteNowObject.WorkflowName,
                                                                    Convert.ToInt32(canExecuteNowObject.StepNumber),
                                                                    tex.Message,
                                                                    canExecuteNowObject.RunId);

                    await context.CallActivityAsync(CallNames.LogError, errorEntity);
                }
                catch (Exception e)
                {
                    // log to table error
                    LogErrorEntity errorEntity = new(canExecuteNowObject.WorkflowName,
                                                                    Convert.ToInt32(canExecuteNowObject.StepNumber),
                                                                    e.Message,
                                                                    canExecuteNowObject.RunId);

                    await context.CallActivityAsync(CallNames.LogError, errorEntity);
                }
                finally
                {
                    cts.Dispose();
                }
            }
        }

        /// <summary>
        /// Durable entity to keep a count for each run and each step in the run
        /// </summary>
        [Function(ScaleGroupCalls.CanExecuteNowInScaleGroupCount)]
        public static Task CanExecuteNowInScalingGroupCounter([EntityTrigger] TaskEntityDispatcher dispatcher)
            => dispatcher.DispatchAsync(operation =>
            {
                int current = operation.State.GetState(typeof(int)) is int i ? i : 0;
                object result = null;

                switch (operation.Name)
                {
                    case MicroflowEntityKeys.Add:
                        operation.State.SetState(current + 1);
                        break;
                    case MicroflowEntityKeys.Subtract:
                        operation.State.SetState(current <= 0 ? 0 : current - 1);
                        break;
                    case MicroflowEntityKeys.Read:
                        result = current;
                        break;
                }

                return new ValueTask<object>(result);
            });

        [Function(ScaleGroupCalls.ScaleGroupMaxConcurrentInstanceCount)]
        public static Task ScaleGroupMaxConcurrentInstanceCounter([EntityTrigger] TaskEntityDispatcher dispatcher)
            => dispatcher.DispatchAsync(operation =>
            {
                ScaleGroupState current = operation.State.GetState(typeof(ScaleGroupState)) as ScaleGroupState;
                object result = null;

                switch (operation.Name.ToLowerInvariant())
                {
                    case MicroflowEntityKeys.Set:
                        operation.State.SetState(operation.GetInput<ScaleGroupState>());
                        break;
                    case MicroflowEntityKeys.Read:
                        result = current;
                        break;
                }

                return new ValueTask<object>(result);
            });
    }
}
#endif
