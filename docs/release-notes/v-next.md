# v-next

## @newheap/platform-common: NOT LIKE filters, count-only requests and error texts

`FilterRequestOptions.notLike` and `CollectionHttpRequestOptions.notLike` send `NOT LIKE`.
`countOnly: true` on collection request options sends `countOnly=true` from `getCollection` and
`getSimpleCollection`; without it nothing extra is sent. The `nh-common` translations bring English
and Dutch texts for the `nh-common.collection.*` keys of `ToTaskResult` and for `nh-common.read-only.active`,
which a client can show when a write is refused with the code `read-only`.
