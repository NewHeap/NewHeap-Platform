---
id: nh-frontend-root-configuration
title: "Root configuration with compatible opt-ins"
area: frontend
reference: frontend-root-configuration
summary: "Register NhCommonModule once at the root, explicitly enable recommended optimizations without changing library defaults for existing consumers, and let the form own the value of a dropdown or custom control."
sample-cases: ["SPM-112", "SPM-121", "SPM-215", "SPM-148", "SPM-106", "SPM-094"]
public-symbols: ["NhCommonModule", "NhHttpNhCommonModuleConfig", "NhFormDropDownNhCommonModuleConfig", "NhCommonModuleConfig", "AuthenticationNhCommonModuleConfig", "NhTranslateBrowserLoader", "nhTranslateBrowserLoaderFactory", "NhFormDropDownComponent", "NhFormDropDownSettings", "AbstractValueAccessor"]
skills: ["newheap-frontend-development"]
providers: ["frontend"]
risk: critical
---
## Preferred approach

Call `NhCommonModule.forRoot(...)` exactly once at the application root and import only `NhCommonModule` in features. Only `forRoot` registers the application-wide providers: `HttpClient` with the NewHeap interceptors, the `ErrorHandler` mapping and the configuration initializer. Plain `NhCommonModule` registers none, so a feature module, lazy NgModule or standalone component that imports it shares the root `HttpClient`, the application's own interceptors and the GET deduplication. Services such as `NhCookieService` and `NhInternetConnectionService` are `providedIn: 'root'`. For new implementations, explicitly enable `deduplicateGetRequests` and `deferLazyLoadUntilOpened` in the root configuration. Use translated option builders for enum dropdowns. Let a deferred dropdown resolve an existing selected value through `selectedLazyLoadLambda` before it opens, and reuse the same in-flight lookup.

Bind `nh-form-dropdown` to a form control and let the form own the value. The dropdown takes a new value only from a user selection, check all or uncheck all, so a value set from code stays selected, also when `selectedLazyLoadLambda` answers synchronously from a cache. Single-select yields the chosen value itself, including `0` and `false`, and multi-select yields an array; type the control to match. Create one `NhFormDropDownSettings` object per dropdown and keep the settings object stable: every new settings object reloads the options. Use `imageGetLambda` and `classesGetLambda` for per-option presentation; they apply to every loading mode. With `closeOnSelect`, `closed` follows the chosen value. A separate button may open the list through `toggleDropdown()`; while that click is still being dispatched the list opens right after it, so react to `opened` rather than to the call. Escape closes an open list, returns focus to its toggle button and leaves a surrounding modal open.

A custom form control extends `AbstractValueAccessor` and assigns a user's change to `value`, which reports it through `onChange`. `writeValue` only stores what the form writes, so `setValue`, `patchValue`, `reset` and an `ngModel` binding emit `valueChanges` once, keep the control pristine and emit no `ngModelChange` at initialization.

Give a legacy `nh-form-dropdown` a field name with `labelledBy="field-label-id"` pointing to its visible label text, or `[ariaLabel]="'module.field' | translate"` when there is no visible label. `labelledBy` takes precedence. The toggle retains that name when empty or selected and exposes its displayed value as an accessible description. Native wrapping labels remain available when neither input is supplied; otherwise an unnamed toggle receives the translated generic fallback `nh-common.form-dropdown.label`, which is not a substitute for a field-specific name. Both loading modes expose `aria-haspopup="menu"`, `aria-expanded` and, while open, `aria-controls` referencing a unique menu. Options are `menuitemradio` for single selection and `menuitemcheckbox` for multiple selection, with current `aria-checked` and `aria-disabled`; filtering, lazy results and external form writes keep those states current. Search, bulk actions, group headings and empty/loading messages are not selectable options. Prefer the new select entry point for new forms; these semantics preserve the legacy dropdown's value and loading contract.

The package supports Angular 20.3.28+, 21 and 22. Choose peer dependency versions compatible with the consumer's Angular version, including the datatable and cookie service.

Collection and mutate bases expose `NhToastrService` through their protected `toastrService`. Register `provideNhToastr(...)` from `@newheap/nh-toastr` in the root providers and render one `NhToastrContainerComponent` in the shell. When upgrading from `ngx-toastr`, replace its module registration and direct service injections, remove its stylesheet, and adapt custom toast components or options outside `NhToastrConfig`.

Load the application's texts with `nhTranslateBrowserLoaderFactory`, which reads `{browserLoaderPrefix}/{language}.json`. A regional language such as `nl-NL`, `nl_BE` or `en-GB` whose file does not exist gets the texts of its base language (`nl.json`, `en.json`), as the libraries' own texts already do, so keep one file per language and add a regional file only for texts that differ; a regional file that exists is used as it is, without merging. Only a `404` counts as a missing file: serve the translation folder so that a missing file answers `404`, not the application's `index.html`.

GET deduplication remains GET-only, ends when the source request finalizes, and distinguishes authorization, cookie, language, and active-division headers. The library defaults for these opt-ins remain `false` for upgrade compatibility.

Set `apiBaseUrl` and `authApiBaseUrl` explicitly to where the API is, such as `/api` or `https://api.example.com`. The authentication and active-division interceptors add the access token and `X-NH-ActiveDivisionId`, and the server interceptor forwards session cookies, only to a request on the base URL's origin whose path is the base path or continues it after a `/`. An empty base stands for the application's own origin. With `authType: 'header'` the token always goes to requests under `authApiBaseUrl`, which the library's own logout, impersonation, two-factor and passkey calls need; `addAuthTokensToRequests: false` stops it only for requests under `apiBaseUrl`.

## Avoid

- Repeating `forRoot` in a lazy feature or standalone component.
- Relying on plain `NhCommonModule` for `HttpClient` or the interceptors in a feature or test; they come from the root registration, and a test provides `provideHttpClient()` and `provideHttpClientTesting()` itself.
- Turning a recommended sample opt-in into a new global library default.
- Deduplicating POST, PUT, PATCH, or DELETE requests.
- Duplicating enum labels or numeric assumptions in templates.
- Creating `NhFormDropDownSettings` in a template expression or getter, which reloads the options on every new object.
- Skipping the first `valueChanges` or `ngModelChange`, or resetting the dirty state after `setValue`, to work around a written value being reported back; written values are not reported.
- Typing a single-select dropdown control as an array, or treating `0` and `false` as no selection.
- Leaving the API bases empty when the API runs on another origin, or adding the access token to other origins in an interceptor of your own.

The legacy dropdown retains selected labels while a lazy request is pending or fails. It exposes aria-busy and translated form.form-dropdown.loading feedback for lazy and non-lazy loads. Selected-value lookup errors also end loading. Keep theme-specific loading styles in the consumer.

## Verification

In SPM-121 and SPM-215, inspect an empty and selected dropdown by its field name, open and close it, select and reset values, filter the options and check the menu's checked state. Check single and multiple selection and a deferred response; each open menu must have its own ID and a matching `aria-controls`. Run `form-dropdown.rendered.spec.ts` for the DOM regression checks.

Test with the opt-ins enabled in the consumer and test the library defaults separately as `false`. Check that a page that imports plain `NhCommonModule` and injects `HttpClient` gets the root `HttpClient` and runs the application's own interceptors. Verify request deduplication with different authorization, division, and language headers, and test a deferred dropdown with a preselected value. Set a dropdown value from code while the selected-value lookup answers synchronously and check that it stays selected, emits one `valueChanges` and leaves the control pristine; choose an option with the id `0` in single-select mode; check that `closed` follows the chosen value with `closeOnSelect` and that Escape closes the list. Verify that a regional language without its own translation file shows the texts of its base language. Verify that an API request carries the access token and active division, and that another origin, a longer host name that starts with the API's host and a path beside the base receive neither.

Build the package on the oldest supported Angular baseline and compile consumers on Angular 20, 21 and 22 using `npm --prefix src/Front-end run nh-common:test:compatibility`.
