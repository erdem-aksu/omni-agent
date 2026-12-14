using OmniAgent.Data;
using Volo.Abp.ObjectMapping;

namespace OmniAgent.Agents;

internal static class AutomationMerger
{
    public static void MapToExisting(IObjectMapper objectMapper, AutomationUpsertDto source, Automation destination)
    {
        objectMapper.Map(source, destination);
        MergeSteps(objectMapper, source, destination);
    }

    public static Automation Create(IObjectMapper objectMapper, AutomationUpsertDto source)
    {
        var automation = objectMapper.Map<AutomationUpsertDto, Automation>(source);
        MergeSteps(objectMapper, source, automation);
        return automation;
    }

    private static void MergeSteps(IObjectMapper objectMapper, AutomationUpsertDto source, Automation destination)
    {
        CollectionMerger.MergeByKey(
            destination.Steps,
            source.Steps,
            x => x.Order,
            x => x.Order,
            (stepSource, stepDestination) => MapStepToExisting(objectMapper, stepSource, stepDestination),
            stepSource => CreateStep(objectMapper, stepSource)
        );
    }

    private static void MapStepToExisting(IObjectMapper objectMapper, AutomationStepUpsertDto source, AutomationStep destination)
    {
        objectMapper.Map(source, destination);
        MergeStepParameters(objectMapper, source, destination);
    }

    private static AutomationStep CreateStep(IObjectMapper objectMapper, AutomationStepUpsertDto source)
    {
        var step = objectMapper.Map<AutomationStepUpsertDto, AutomationStep>(source);
        MergeStepParameters(objectMapper, source, step);
        return step;
    }

    private static void MergeStepParameters(IObjectMapper objectMapper, AutomationStepUpsertDto source, AutomationStep destination)
    {
        CollectionMerger.MergeByKey(
            destination.Parameters,
            source.Parameters,
            x => x.Name,
            x => x.Name,
            (parameterSource, parameterDestination) => objectMapper.Map(parameterSource, parameterDestination),
            parameterSource => objectMapper.Map<AutomationStepParameterDto, AutomationStepParameter>(parameterSource)
        );
    }
}