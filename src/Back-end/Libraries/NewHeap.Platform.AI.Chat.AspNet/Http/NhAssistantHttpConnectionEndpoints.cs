using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace NewHeap.Platform.AI.Chat.AspNet.Http;

/// <summary>
/// The administration of HTTP connections under <c>admin/http-connections</c>, behind the admin policy of the
/// administration group. Mapped only when the application registered them with
/// <see cref="NhAssistantHttpConnections.AddHttpConnections"/>; otherwise none of these routes exists. Every
/// endpoint calls <see cref="INhAssistantHttpConnections"/>.
/// </summary>
internal static class NhAssistantHttpConnectionEndpoints
{
    private const string Prefix = "http-connections";

    public static void MapAdmin(RouteGroupBuilder admin)
    {
        if (((IEndpointRouteBuilder)admin).ServiceProvider.GetService<NhAssistantHttpConnectionRegistration>() is null)
        {
            return;
        }

        admin.MapGet(Prefix + "/settings", GetSettings)
            .WithName("NhAssistantAdminGetHttpConnectionSettings")
            .WithSummary("Read what HTTP connections may use")
            .WithDescription("The authentication modes the code allows (authModes), the hosts the configuration allows (allowedHosts; empty allows none) and whether the application's host source allows hosts its data names next to them, read per call (hostSource), whether http.send is registered next to http.get (sendEnabled), whether a connection may have a send tool of its own (sendToolPerConnectionAllowed) and drop its individual decision (sendToolWithoutIndividualDecisionAllowed), whether a host that resolves into a private network is refused (privateNetworksBlocked) and the private hosts the code still allows (allowedPrivateHosts), and the bounds of one request: maxResponseBytes, maxRequestBytes and requestTimeoutSeconds.")
            .Produces<NhAssistantHttpConnectionSettingsDto>()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden);
        admin.MapGet(Prefix, ListAsync)
            .WithName("NhAssistantAdminGetHttpConnections")
            .WithSummary("List HTTP connections")
            .WithDescription("Every HTTP connection by id, with its base address, authentication mode, whether a secret is stored (hasSecret) or the reference that names it, whether it is enabled, whether the code still allows its mode (authModeAllowed), its own send tool (ownSendTool, ownSendToolRequiresIndividualDecision and, while it is offered, ownSendToolId) and its last test. Never a secret.")
            .Produces<NhAssistantHttpConnectionDto[]>()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden);
        admin.MapPost(Prefix, CreateAsync)
            .WithName("NhAssistantAdminCreateHttpConnection")
            .WithSummary("Create an HTTP connection")
            .WithDescription("Stores a connection: id (dash-case, at most 40 characters, shared with the MCP servers), displayName, url (the base address on an allowed host, without a query or fragment), authMode, headerName for api-key, userName for basic, the write-only secret or a secretReference, clientCertificateReference, isEnabled, and ownSendTool and ownSendToolRequiresIndividualDecision for a send tool of its own, http.send.{id} (off and true when left out). The secret is protected and never returned. 400 assistant-validation with errors per field (authMode: not-allowed for a mode the code leaves out; ownSendTool: not-allowed and ownSendToolRequiresIndividualDecision: not-allowed for what the code does not allow), 400 assistant-http-host-blocked for an address the host rules refuse, 409 assistant-http-connection-exists for a taken id, 403 assistant-agent-rights-forbidden under UseAgentRightsPolicy. Audited as AdminHttpConnectionCreated.")
            .Produces<NhAssistantHttpConnectionDto>(StatusCodes.Status201Created)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status503ServiceUnavailable);
        admin.MapPut(Prefix + "/{id}", UpdateAsync)
            .WithName("NhAssistantAdminUpdateHttpConnection")
            .WithSummary("Update an HTTP connection")
            .WithDescription("Changes the connection with the fields of creating one. An omitted secret, secretReference, userName, ownSendTool or ownSendToolRequiresIndividualDecision keeps the stored value and an empty secret, reference or user name clears it; a changed url or authMode gives the connection's own send tool a new contract; a stored secret or reference is kept only while the address's origin, the mode and the api-key header stay the same. 404 assistant-http-connection-not-found, and the failures of creating one. Audited as AdminHttpConnectionUpdated.")
            .Produces<NhAssistantHttpConnectionDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status503ServiceUnavailable);
        admin.MapDelete(Prefix + "/{id}", DeleteAsync)
            .WithName("NhAssistantAdminDeleteHttpConnection")
            .WithSummary("Remove an HTTP connection")
            .WithDescription("Removes the connection; a tool call that names it afterwards fails with assistant-http-connection-not-found. 404 for an unknown connection. Audited as AdminHttpConnectionDeleted.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound);
        admin.MapPost(Prefix + "/{id}/test", TestAsync)
            .WithName("NhAssistantAdminTestHttpConnection")
            .WithSummary("Test an HTTP connection")
            .WithDescription("Sends the harmless request GET of the base address with the connection's credential and outbound rules, reads nothing of the answer and keeps nothing of it. ok is true when the server answered without refusing the credential (any status but 401, 403 and 5xx), with the status; otherwise the code, such as assistant-http-host-blocked, assistant-http-private-network-blocked, assistant-http-unreachable, assistant-http-redirect-refused or assistant-http-error-status. Recorded as the connection's last test. 404 for an unknown connection. Audited as AdminHttpConnectionTested.")
            .Produces<NhAssistantHttpConnectionTestResultDto>()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound);
    }

    private static IResult GetSettings(INhAssistantHttpConnections connections)
    {
        return NhAssistantAdminEndpoints.Json(connections.GetSettings(), NhAssistantHttpConnectionJsonSerializerContext.Default.NhAssistantHttpConnectionSettingsDto);
    }

    private static async Task<IResult> ListAsync(HttpContext httpContext, INhAssistantHttpConnections connections)
    {
        var listed = await connections.ListAsync(httpContext.RequestAborted);
        return NhAssistantAdminEndpoints.Json(listed.ToArray(), NhAssistantHttpConnectionJsonSerializerContext.Default.NhAssistantHttpConnectionDtoArray);
    }

    private static async Task<IResult> CreateAsync(HttpContext httpContext, INhAssistantHttpConnections connections)
    {
        var actor = await NhAssistantAdminEndpoints.ActorAsync(httpContext);
        if (actor is null)
        {
            return NhAssistantAdminEndpoints.ContextUnavailable();
        }
        var body = await NhAssistantAdminEndpoints.ReadAsync(httpContext, NhAssistantHttpConnectionJsonSerializerContext.Default.NhAssistantHttpConnectionRequest);
        if (body is null)
        {
            return NhAssistantAdminEndpoints.Validation();
        }

        var created = await connections.CreateAsync(body, actor, httpContext.RequestAborted);
        return created.Success
            ? new CreatedJson<NhAssistantHttpConnectionDto>(
                $"{httpContext.Request.PathBase}{httpContext.Request.Path.Value?.TrimEnd('/')}/{created.Data!.Id}",
                created.Data,
                NhAssistantHttpConnectionJsonSerializerContext.Default.NhAssistantHttpConnectionDto)
            : NhAssistantAdminEndpoints.Failure(created);
    }

    private static async Task<IResult> UpdateAsync(string id, HttpContext httpContext, INhAssistantHttpConnections connections)
    {
        var actor = await NhAssistantAdminEndpoints.ActorAsync(httpContext);
        if (actor is null)
        {
            return NhAssistantAdminEndpoints.ContextUnavailable();
        }
        var body = await NhAssistantAdminEndpoints.ReadAsync(httpContext, NhAssistantHttpConnectionJsonSerializerContext.Default.NhAssistantHttpConnectionRequest);
        if (body is null)
        {
            return NhAssistantAdminEndpoints.Validation();
        }

        // The route names the connection; an id in the body changes nothing.
        var updated = await connections.UpdateAsync(body with { Id = id }, actor, httpContext.RequestAborted);
        return updated.Success
            ? NhAssistantAdminEndpoints.Json(updated.Data!, NhAssistantHttpConnectionJsonSerializerContext.Default.NhAssistantHttpConnectionDto)
            : NhAssistantAdminEndpoints.Failure(updated);
    }

    private static async Task<IResult> DeleteAsync(string id, HttpContext httpContext, INhAssistantHttpConnections connections)
    {
        var actor = await NhAssistantAdminEndpoints.ActorAsync(httpContext);
        if (actor is null)
        {
            return NhAssistantAdminEndpoints.ContextUnavailable();
        }

        var deleted = await connections.DeleteAsync(id, actor, httpContext.RequestAborted);
        return deleted.Success ? TypedResults.NoContent() : NhAssistantAdminEndpoints.Failure(deleted);
    }

    private static async Task<IResult> TestAsync(string id, HttpContext httpContext, INhAssistantHttpConnections connections)
    {
        var actor = await NhAssistantAdminEndpoints.ActorAsync(httpContext);
        if (actor is null)
        {
            return NhAssistantAdminEndpoints.ContextUnavailable();
        }

        var tested = await connections.TestAsync(id, actor, httpContext.RequestAborted);
        return tested.Success
            ? NhAssistantAdminEndpoints.Json(tested.Data!, NhAssistantHttpConnectionJsonSerializerContext.Default.NhAssistantHttpConnectionTestResultDto)
            : NhAssistantAdminEndpoints.Failure(tested);
    }

    private sealed class CreatedJson<T>(string location, T value, JsonTypeInfo<T> typeInfo) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.StatusCode = StatusCodes.Status201Created;
            httpContext.Response.Headers.Location = location;
            return httpContext.Response.WriteAsJsonAsync(value, typeInfo, cancellationToken: httpContext.RequestAborted);
        }
    }
}

[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web,
    DefaultIgnoreCondition = JsonIgnoreCondition.Never)]
[JsonSerializable(typeof(NhAssistantHttpConnectionSettingsDto))]
[JsonSerializable(typeof(NhAssistantHttpConnectionDto))]
[JsonSerializable(typeof(NhAssistantHttpConnectionDto[]))]
[JsonSerializable(typeof(NhAssistantHttpConnectionRequest))]
[JsonSerializable(typeof(NhAssistantHttpConnectionTestResultDto))]
internal sealed partial class NhAssistantHttpConnectionJsonSerializerContext : JsonSerializerContext;
