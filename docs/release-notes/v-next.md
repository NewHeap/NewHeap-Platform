# v-next

## NewHeap.Platform.Common, NewHeap.Platform.AspNet.Common and NewHeap.Platform.AI.AspNet.Mvc: collection filters and count-only requests

The collection runtime knows `NOT LIKE`: it keeps the rows that `LIKE` does not match, rows
without text included, with the same case rule on SQL Server and PostgreSQL. An empty `IN` list
matches no rows and an empty `NOT IN` list excludes none, in every list form and inside a
collection's items. `CountOnly` on every collection request model (`countOnly=true`) counts with
search and filters and returns the envelope with `totalCount` and no items, without reading the
page. The AI bridge gateway's count request asks NewHeap collection actions for `countOnly=true`.

Every filter node is checked before the query runs, also on the options-based path and for
configured keys. The base controllers and the new `NhInvalidCollectionFilterExceptionFilter`,
which `AddNewHeapPlatformAspNetCommon` adds to MVC, answer a rejected filter with `400` and the
readable message under the empty key, as before, also for custom actions that do not catch the
exception. `InvalidFilterCollectionResultException` also carries a safe `Code` from
`NhCollectionFailureCodes` and a `MessageKey` (`nh-common.collection.*`); `ToTaskResult` turns it
into a failed result named by the code for service code.

| Breaking change | Required action |
| --- | --- |
| A custom action that lets `InvalidFilterCollectionResultException` escape answers `400` with the message under the empty key instead of `500`. | Remove try/catch blocks that only turned it into a `400`; to map it yourself, remove `NhInvalidCollectionFilterExceptionFilter` in `ConfigureMvc`. |
| An empty `IN` list matches no rows instead of every row. | Leave an `IN` filter out of the request when its empty selection means "no filter". |
| An unknown operator, an operator the member does not support (`LIKE` on a number, `>` on text or a Boolean) and `null` for a member that cannot be null fail as invalid filters (`400`) instead of `500`. | Correct the client's filter; the message names the key, operator or value. |
| `NhCollectionContractMetadata.SupportedFilterOperators`, and so the AI bridge's filter fields, include `NOT LIKE`; the canonical count request adds `countOnly=true`. | Refresh stored AI tool catalogs or snapshots that list operators or count requests. |
| `BaseCollectionRequestModel` has `CountOnly`, which a request model's own `CountOnly` property hides. | Remove the own property and use the platform's. |

## NewHeap.Platform.AspNet.Common: read-only switch for maintenance windows

`AddNewHeapReadOnlyMode` registers a switch that `UseNewHeapPlatformAspNetCommon` places after
authentication, CORS and request localization. While
`NewHeap:PlatformAspNetCommon:ReadOnlyMode:Enabled` is on, every request other than `GET`, `HEAD`
and `OPTIONS` answers `423 Locked` with `{"code": "read-only", "message": "..."}`, the message being
the configured `Message` or `NhReadOnlyMode.DefaultMessage`; the platform's sign-in, refresh and sign-out paths, `/hub` and `OpenPaths`
stay open. `AddNewHeapReadOnlyModeFile` keeps the value in a reloading file outside the published
folder, so the switch turns on and off without a restart. `UseNewHeapReadOnlyMode` places it in a
pipeline the application builds itself. Nothing changes until an application registers it.

## @newheap/platform-common: NOT LIKE filters, count-only requests and error texts

`FilterRequestOptions.notLike` and `CollectionHttpRequestOptions.notLike` send `NOT LIKE`.
`countOnly: true` on collection request options sends `countOnly=true` from `getCollection` and
`getSimpleCollection`; without it nothing extra is sent. The `nh-common` translations bring English
and Dutch texts for the `nh-common.collection.*` keys of `ToTaskResult` and for `nh-common.read-only.active`,
which a client can show when a write is refused with the code `read-only`.
