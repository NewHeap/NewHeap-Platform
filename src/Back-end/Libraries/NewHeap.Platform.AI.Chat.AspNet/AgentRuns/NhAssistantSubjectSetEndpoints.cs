using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// Subject sets composed in the administration (AO-9): the sources code declares, the sets with their
/// versions, a save, a removal and a preview with the administrator's own rights.
/// </summary>
internal static class NhAssistantSubjectSetEndpoints
{
    /// <summary>
    /// Maps the endpoints into the administration group, which already requires the admin policy.
    /// </summary>
    public static void MapAdmin(RouteGroupBuilder admin)
    {
        admin.MapGet("subject-sets", GetAsync)
            .WithName("NhAssistantAdminGetSubjectSets")
            .WithSummary("List the sources and subject sets as data")
            .WithDescription("Returns the gateway resources code declares as sources of subject sets (AddGatewaySubjectSource), each with its subject type, id field, maximum per tick, whether the gateway publishes it now and the filter and order fields it offers, and the subject sets an administrator composed with their live version, whether they are in effect and the data triggers that name them.")
            .Produces<NhAssistantSubjectSetsDto>();
        admin.MapGet("subject-sets/{name}/versions", GetVersionsAsync)
            .WithName("NhAssistantAdminGetSubjectSetVersions")
            .WithSummary("List the versions of a subject set as data")
            .WithDescription("Returns every version, newest first, with its status (live or superseded), its source, filters, order and maximum, who stored it when and why. An unknown name answers an empty list.")
            .Produces<NhAssistantSubjectSetVersionDto[]>();
        admin.MapPut("subject-sets/{name}", SaveAsync)
            .WithName("NhAssistantAdminSaveSubjectSet")
            .WithSummary("Add or change a subject set as data")
            .WithDescription("Stores the next version of the set, which data schedules that name it read from their next tick: a description, a declared source, filters and an order the gateway offers for its resource, and a maximum per tick up to the source's. A name of a set in code answers 409 assistant-subject-set-in-code, a source code does not declare or the gateway does not publish 400 assistant-subject-source-not-found, a field, operator or value the gateway does not offer 400 assistant-subject-set-field-invalid with field errors per filter or order, a stale expectedVersion 409 assistant-version-conflict.")
            .Produces<NhAssistantSubjectSetDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapDelete("subject-sets/{name}", RemoveAsync)
            .WithName("NhAssistantAdminRemoveSubjectSet")
            .WithSummary("Remove a subject set as data")
            .WithDescription("Takes the set out of effect; its versions stay as history. While a data trigger names it 409 assistant-subject-set-in-use; without a live version 404 assistant-subject-set-not-found; a stale expectedVersion 409.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapPost("subject-sets/preview", PreviewAsync)
            .WithName("NhAssistantAdminPreviewSubjectSet")
            .WithSummary("Preview the objects a subject set selects")
            .WithDescription("Reads the set's resource through the gateway with the administrator's own rights, never an agent's, and returns how many objects match its filters and the first of them in its order, at most 20 and at most its maximum per tick, with their names. The definition is checked as a save checks it; a refusal of the gateway answers with its code.")
            .Produces<NhAssistantSubjectSetPreviewDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest);
    }

    private static async Task<IResult> GetAsync(HttpContext httpContext, INhAssistantSubjectSets sets)
    {
        return NhAssistantAdminEndpoints.Json(
            await sets.GetAsync(httpContext.RequestAborted),
            NhAssistantSubjectSetJsonSerializerContext.Default.NhAssistantSubjectSetsDto);
    }

    private static async Task<IResult> GetVersionsAsync(string name, HttpContext httpContext, INhAssistantSubjectSets sets)
    {
        var versions = await sets.GetVersionsAsync(name, httpContext.RequestAborted);
        return NhAssistantAdminEndpoints.Json(
            versions.ToArray(),
            NhAssistantSubjectSetJsonSerializerContext.Default.NhAssistantSubjectSetVersionDtoArray);
    }

    private static async Task<IResult> SaveAsync(string name, HttpContext httpContext, INhAssistantSubjectSets sets)
    {
        var actor = await NhAssistantAdminEndpoints.ActorAsync(httpContext);
        if (actor is null)
        {
            return NhAssistantAdminEndpoints.ContextUnavailable();
        }
        var body = await NhAssistantAdminEndpoints.ReadAsync(
            httpContext,
            NhAssistantSubjectSetJsonSerializerContext.Default.NhAssistantSubjectSetRequest);
        if (body is null)
        {
            return NhAssistantAdminEndpoints.Validation();
        }

        var result = await sets.SaveAsync(name, body, actor, httpContext.RequestAborted);
        return result.Success
            ? NhAssistantAdminEndpoints.Json(result.Data!, NhAssistantSubjectSetJsonSerializerContext.Default.NhAssistantSubjectSetDto)
            : NhAssistantAdminEndpoints.Failure(result);
    }

    private static async Task<IResult> RemoveAsync(
        string name,
        int? expectedVersion,
        string? reason,
        HttpContext httpContext,
        INhAssistantSubjectSets sets)
    {
        var actor = await NhAssistantAdminEndpoints.ActorAsync(httpContext);
        if (actor is null)
        {
            return NhAssistantAdminEndpoints.ContextUnavailable();
        }

        var result = await sets.RemoveAsync(name, expectedVersion, actor, reason, httpContext.RequestAborted);
        return result.Success ? TypedResults.NoContent() : NhAssistantAdminEndpoints.Failure(result);
    }

    private static async Task<IResult> PreviewAsync(HttpContext httpContext, INhAssistantSubjectSets sets)
    {
        var body = await NhAssistantAdminEndpoints.ReadAsync(
            httpContext,
            NhAssistantSubjectSetJsonSerializerContext.Default.NhAssistantSubjectSetRequest);
        if (body is null)
        {
            return NhAssistantAdminEndpoints.Validation();
        }

        var result = await sets.PreviewAsync(body, httpContext.RequestAborted);
        return result.Success
            ? NhAssistantAdminEndpoints.Json(result.Data!, NhAssistantSubjectSetJsonSerializerContext.Default.NhAssistantSubjectSetPreviewDto)
            : NhAssistantAdminEndpoints.Failure(result);
    }
}

[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web,
    DefaultIgnoreCondition = JsonIgnoreCondition.Never)]
[JsonSerializable(typeof(NhAssistantSubjectSetsDto))]
[JsonSerializable(typeof(NhAssistantSubjectSetDto))]
[JsonSerializable(typeof(NhAssistantSubjectSetVersionDto[]))]
[JsonSerializable(typeof(NhAssistantSubjectSetRequest))]
[JsonSerializable(typeof(NhAssistantSubjectSetPreviewDto))]
internal sealed partial class NhAssistantSubjectSetJsonSerializerContext : JsonSerializerContext;
