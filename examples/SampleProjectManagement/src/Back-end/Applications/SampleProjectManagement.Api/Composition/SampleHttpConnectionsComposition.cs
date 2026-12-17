using NewHeap.Platform.AI;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.Http;
using SampleProjectManagement.Core.Services;

namespace SampleProjectManagement.Api.Composition;

/// <summary>
/// SPM-414 and SPM-415: the governed HTTP tool on named connections (AO-8). The delivery check is an agent without
/// a model whose rules are a rule script: it reads the supplier's order of a project through the connection
/// <see cref="ConnectionId"/> with <c>http.get</c>, and when the supplier reports the order delayed it asks the
/// supplier for a new date through <c>http.send</c>. The supplier's system has an ordinary API and no MCP server;
/// no developer writes a tool for it. An administrator sets up the connection in the administration (a base
/// address on a host the configuration allows, and its secret, which is never shown again), and the script names
/// the connection, never an address.
/// <para>
/// <c>http.send</c> leaves the application, so it always needs a person's approval: the code's ceiling lets a
/// version opt in to it as its one write (<c>AllowWrites</c>), and the write becomes a proposal for the project's
/// approvers, decided on its own. A dry run reads the supplier for real and records the send as a proposal it
/// would make, without sending it (SPM-414). The outbound rules refuse a host outside the configuration's list, an
/// address in a private network, a redirect, a full address in a path, a too-large answer and an answer that is no
/// text, JSON or CSV, and send nothing they refuse (SPM-415).
/// </para>
/// <para>
/// Asking the supplier for a new date is routine, so the code also lets an administrator give a connection a send
/// tool of its own, <c>http.send.{connection}</c>, and let its requests be decided together (AO-15,
/// <c>AllowSendToolPerConnection</c>). The administrator gives the supplier's connection
/// <c>http.send.supplier</c>; its requests are a kind of action of their own that the project's approvers decide with
/// "Decide all", while every request of the generic <c>http.send</c> stays a card of its own. The agent gets the
/// tools of single connections through its selector and grant <c>http.send.*</c>, and the rule script ceiling allows
/// them as writes by the same prefix, so a new connection needs no new code. The tool still needs approval: nothing
/// runs without a person.
/// </para>
/// The hosts come from <c>NewHeap:AI:Assistant:HttpConnections:AllowedHosts</c>; the development settings allow
/// the supplier's host. Call it after <c>AddSampleIntakeReviewer</c>, which registers the project subject type and
/// the approval policy.
/// </summary>
public static class SampleHttpConnectionsComposition
{
    public const string AgentId = "sample-delivery-check";

    /// <summary>The name of the supplier's connection, which an administrator gives it.</summary>
    public const string ConnectionId = "supplier";

    /// <summary>The send tools of single connections, as selector, grant and write of the ceiling: <c>http.send.*</c>.</summary>
    public const string SendToolsPerConnection = NhAssistantHttpConnections.SendToolPrefix + "*";

    /// <summary>
    /// The script an administrator saves as the delivery check's rules (SPM-414): the body of an async function that
    /// reads the project's order at the supplier and, when it is delayed, asks for a new date. The send needs
    /// approval, so it returns a proposal and the script goes on. It is data, not code.
    /// </summary>
    public const string DeliveryCheckScript = """
        const order = await tools.http_get_v1({ connection: "supplier", path: "/orders/" + subject.id, query: { fields: "status,expected" } });
        if (!order.success) {
          handOver("The supplier's order could not be read (" + order.code + ").");
          return;
        }
        if (order.data.json.status !== "delayed") {
          done("The supplier reports the order " + order.data.json.status + "; nothing to ask.");
          return;
        }
        const asked = await tools.http_send_v1({
          connection: "supplier",
          method: "POST",
          path: "/orders/" + subject.id + "/date-requests",
          body: { reason: "The project's deadline depends on this delivery." }
        });
        done("The order is delayed; asking the supplier for a new date " + (asked.success ? "was sent" : "waits for approval (" + asked.code + ")") + ".");
        """;

    /// <summary>
    /// The same check with the supplier's own send tool (AO-15): <c>tools.http_send_supplier_v1</c> takes the request
    /// without the connection, which the tool names itself. An administrator saves it once the connection has the tool
    /// and opts the version in to <c>http.send.supplier</c>. It is data, not code.
    /// </summary>
    public const string DeliveryCheckOwnToolScript = """
        const order = await tools.http_get_v1({ connection: "supplier", path: "/orders/" + subject.id, query: { fields: "status,expected" } });
        if (!order.success) {
          handOver("The supplier's order could not be read (" + order.code + ").");
          return;
        }
        if (order.data.json.status !== "delayed") {
          done("The supplier reports the order " + order.data.json.status + "; nothing to ask.");
          return;
        }
        const asked = await tools.http_send_supplier_v1({
          method: "POST",
          path: "/orders/" + subject.id + "/date-requests",
          body: { reason: "The project's deadline depends on this delivery." }
        });
        done("The order is delayed; asking the supplier for a new date " + (asked.success ? "was sent" : "waits for approval (" + asked.code + ")") + ".");
        """;

    public static IServiceCollection AddSampleHttpConnections(this IServiceCollection services)
    {
        services.AddNewHeapAssistant(assistant => assistant
            // The tools and the administration's connections; only the organization's credentials. An administrator
            // may give a connection a send tool of its own and let its requests be decided together (AO-15).
            .AddHttpConnections(http => http.AllowSendToolPerConnection(send => send.AllowWithoutIndividualDecision()))
            .AddAgent(new NhAssistantAgentDefinition(
                Id: AgentId,
                Version: 1,
                DisplayNameKey: "nh-assistant.agents.sample-delivery-check.name",
                DescriptionKey: "nh-assistant.agents.sample-delivery-check.description",
                ProfileName: SampleAssistantComposition.ProfileName,
                // Its rules are a script and call no model; the instructions are those of the deadline watch.
                Instructions: ProjectAiAssets.ProjectDeadlineWatchInstructions,
                // http.send.* selects the send tools of single connections, never the generic http.send.
                ToolSelectors: [NhAssistantHttpConnections.GetToolId, NhAssistantHttpConnections.SendToolId, SendToolsPerConnection],
                // Propose: its send becomes a proposal whatever the tool asks; the tool needs approval anyway.
                Autonomy: NhAiAutonomyLevel.Propose,
                RequiredPolicy: SampleAssistantComposition.AccessPolicy))
            .ConfigureAgent(AgentId, agent => agent
                .WorksOn(ProjectSubjects.Type)
                .HideFromChat()
                // The connections carry the organization's credential, so the agent's grant covers its own runs.
                .Grant(NhAssistantHttpConnections.GetToolId, NhAssistantHttpConnections.SendToolId, SendToolsPerConnection)
                .UseApprovalPolicy(SampleIntakeReviewerComposition.ApprovalPolicyId))
            // The code's ceiling: the delivery check may have rule scripts, and a version may opt in to the send, or a
            // connection's own send tool by its prefix, as its one write per run.
            .UseRuleScriptsAsData(scripts => scripts
                .ForAgent(AgentId, ceiling => ceiling
                    .AllowWrites(NhAssistantHttpConnections.SendToolId, SendToolsPerConnection)
                    .MaxWritesPerRun(1))));
        return services;
    }
}
