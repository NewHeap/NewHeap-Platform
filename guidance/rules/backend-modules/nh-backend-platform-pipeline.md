---
id: nh-backend-platform-pipeline
title: "Compose the platform's ASP.NET pipeline"
area: backend
reference: backend-platform-pipeline
summary: "Register the platform with AddNewHeapPlatformAspNetCommon and build its pipeline with UseNewHeapPlatformAspNetCommon; new applications route controllers with endpoint routing only."
sample-cases: ["SPM-097", "SPM-402"]
public-symbols: ["AddNewHeapPlatformAspNetCommon", "UseNewHeapPlatformAspNetCommon", "NewHeapAspNetCommonOptionsBuilder", "UseEndpointRoutingOnly", "NewHeapPlatformAspNetCommonOptionsBuilder", "NewHeapPlatformAspNetCommonApplicationBuilderOptions", "AddNewHeapReadOnlyMode", "UseNewHeapReadOnlyMode", "AddNewHeapReadOnlyModeFile", "NhReadOnlyModeOptions", "NhReadOnlyMode"]
skills: ["newheap-backend-development"]
providers: ["provider-neutral"]
risk: high
---
## Preferred approach

Register the platform once with `AddNewHeapPlatformAspNetCommon` and build the request pipeline
once with `UseNewHeapPlatformAspNetCommon`, which adds the trace identifier, health checks, the
platform's CORS policy, authentication, HSTS and HTTPS redirection, request localization, the
no-follow header, routing, authorization and the endpoints (controllers, the background-operation
hub and the `UseEndpoints` callback). Map application endpoints in that callback or on the
`WebApplication` afterwards.

In a new application, call `UseEndpointRoutingOnly()` on `NewHeapAspNetCommonOptionsBuilder`.
Controllers then share one endpoint-routing table with minimal APIs, hubs and the platform's own
endpoints instead of being served by the old `UseMvc` routing. Routing runs first, before CORS and
authentication, so endpoint metadata applies to controllers too: the authorization middleware
authorizes them, the CORS middleware applies `[EnableCors]` and `[DisableCors]` next to the
platform's CORS policy, and middleware that reads endpoint metadata, such as rate limiting, output
caching or request timeouts added with `UseMiddlewares`, sees controllers too. Map conventional
routes in the `UseEndpoints` callback with `MapControllerRoute` or `MapAreaControllerRoute`.

Without the opt-in, the default stays: MVC runs with `EnableEndpointRouting` off, `UseMvc` serves
every controller through its own route tree and endpoint routing serves everything else, so
`HttpContext.GetEndpoint()` is `null` in a controller request. Before an existing application opts
in, check the differences:

- Authorization handlers receive the `HttpContext` as their resource instead of MVC's
  `AuthorizationFilterContext`; challenges and forbids come from the authorization middleware.
- Code that looks for `AuthorizeFilter` or `IAllowAnonymousFilter` must read `IAuthorizeData` and
  `IAllowAnonymous` endpoint metadata.
- Overlapping routes resolve in one table; equal matches fail with `AmbiguousMatchException`.
- `Url.Action`, `CreatedAtAction` and `CreatedAtRoute` use `LinkGenerator`; compare the links.
- Razor Pages need `MapRazorPages` in the `UseEndpoints` callback.
- Middleware from `UseMiddlewares` runs after routing; rewrite URLs before
  `UseNewHeapPlatformAspNetCommon`.

### Read-only switch for maintenance windows

Register `AddNewHeapReadOnlyMode()` to keep a maintenance window read-only without stopping the
application. `UseNewHeapPlatformAspNetCommon` places the switch after authentication, CORS and
request localization and before the `UseMiddlewares` callback, MVC routing, authorization and the
endpoints. A pipeline that the application builds itself calls `UseNewHeapReadOnlyMode()` at the
same point. While `NewHeap:PlatformAspNetCommon:ReadOnlyMode:Enabled` is `true`, every request other
than `GET`, `HEAD` and `OPTIONS` answers `423 Locked` with
`{"code": "read-only", "message": "..."}`: the configured `Message`, such as the end of the window,
or `NhReadOnlyMode.DefaultMessage`. A client recognizes the refusal by `code`; one that shows it in
its own language uses the `nh-common.read-only.active` translation (`NhReadOnlyMode.MessageKey`). `423` is not
retried by HTTP resilience handlers and does not count as a server failure in monitoring, unlike
`503`. The response carries the platform's CORS headers, so a browser reads it.

The platform's sign-in, refresh and sign-out paths, its passkey and second-factor sign-in steps and
`/hub`, where SignalR negotiates with a `POST`, stay open (`NhReadOnlyMode.PlatformOpenPaths`; turn
them off with `KeepPlatformPathsOpen = false`). Add the application's own paths with
`AddNewHeapReadOnlyMode(options => options.OpenPaths.Add("/account/authorize"))`; a path opens
itself and everything below it by whole segments, after the path base. Every other write, such as
enrolling a second factor, a webhook or `/mcp`, waits until the window is over.

The options are read through `IOptionsMonitor` on every request, so the switch follows its
configuration without a restart when the source reloads. Keep the value outside the published
folder with `builder.Configuration.AddNewHeapReadOnlyModeFile(absolutePath)`, an optional JSON file
that reloads on change, so a deployment does not reset it. An environment variable works too, but
only after the process restarts.

The switch refuses HTTP writes only. Background work that writes checks
`IOptionsMonitor<NhReadOnlyModeOptions>.CurrentValue.Enabled` when it runs and leaves its work for
the next run, as SPM-402's project maintenance job does, or the application removes its recurring
jobs when it starts with the switch on and registers them again with the same ids when it starts
with the switch off. Announce the window before turning the switch on: a banner is itself a write.

## Avoid

- Combining `UseEndpointRoutingOnly()` with `UseMvc(Action<IRouteBuilder>)`, or turning
  `EnableEndpointRouting` off in `ConfigureMvc`; both fail at startup.
- Adding rate-limiting, output-cache or request-timeout metadata to controllers under the default
  routing; without the opt-in that middleware never sees a controller endpoint.
- Calling `UseRouting`, `UseAuthentication` or `UseAuthorization` again around
  `UseNewHeapPlatformAspNetCommon`.
- Keeping the read-only switch in `appsettings.json` of the published folder, where a deployment
  resets it, or turning it on with an environment variable and expecting it to apply without a
  restart.
- Opening a whole area such as `/api` for the read-only switch, or relying on it to stop background
  jobs, message consumers or hosted services that write.
- Refusing writes with `503` during a maintenance window; clients retry it and monitoring counts it as
  an outage.

## Verification

Run `PlatformPipelineRoutingTests`: in both routing modes a controller answers `401` without a
token, `403` without the permission and `200` with it, the platform's CORS policy answers preflight
requests for allowed origins only and adds its header to the response, and only with
`UseEndpointRoutingOnly` does the controller request carry endpoint metadata and bypass `UseMvc`;
the opt-in refuses `UseMvc` routes and `EnableEndpointRouting` turned off at startup.
`NhAiMvcBridgePlatformPipelineTests` shows a delegated gateway read in both modes. SPM-097 opts in
in the sample API's `Program.cs`.

Run `ReadOnlyModeTests`: the switch follows its file without a restart, refuses `POST`, `PUT`,
`PATCH` and `DELETE` with `423`, `code` and `message` and the CORS headers, lets `GET`, `HEAD` and
`OPTIONS`, the platform's sign-in paths, `/hub` and configured open paths through by whole segments,
and answers with a configured message. `ReadOnlyModeSamplesTests` shows SPM-402's maintenance job
waiting for the end of the window on PostgreSQL.
