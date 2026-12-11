# v-next

## @newheap/platform-ai-chat: the technical details section also closes under a plain heading line

A finished answer of the assistant that ends with a section headed "Technical details" or
"Technische details" now shows that section as a closed disclosure also when the heading is a
plain line of its own: the first line of a paragraph that is only that text, in any case and with
at most one colon. Until now it had to be a Markdown heading or that text alone in bold, and a
model that writes its headings as plain lines never got the section closed. A line further down
in a paragraph, a line with other or more words, and a line inside a list, a quotation or a code
block stay as they are; so does a section that a Markdown heading or a horizontal rule follows.
Other headings a model writes as plain lines are not recognized, so everything after the line
belongs to the section. `[collapseTechnicalDetails]="false"` still turns the disclosure off. No
API changes.

## NewHeap.Platform.Media.FileStructureStorage.SqlServer: patched SQL Client cryptography dependency

The SQL Server media provider now requires `Microsoft.Bcl.Cryptography` 10.0.16 or later
(11.0.1 on .NET 11) to address CVE-2026-128145 (GHSA-jhxf-6qff-p2jg). Upgrade the Media release
unit so the patched minimum reaches consuming applications; no API or schema changes are required.

## NewHeap.Platform.Media.Core, NewHeap.Platform.Media.FileStructureStorage.SqlServer, NewHeap.Platform.Media.FileStructureStorage.PostgreSql, NewHeap.Platform.Media.MediaStorage.FileSystem and NewHeap.Platform.Media.MediaStorage.S3Bucket: December 2026 servicing versions of the Microsoft dependencies

The Media packages now require the Microsoft servicing versions of December 2026 of the
framework-aligned packages they reference (`Microsoft.Extensions.*` and
`Microsoft.EntityFrameworkCore.*` at 10.0.16), and the SQL Server provider `Microsoft.Data.SqlClient`
6.1.8 through EF Core. No API or schema changes.

| Breaking change | Required action |
| --- | --- |
| The framework-aligned Microsoft dependencies require 10.0.16 and `Microsoft.Data.SqlClient` 6.1.8. | Raise your own central versions of these packages to at least these; a lower pin fails the restore with a package downgrade (`NU1109` or `NU1605`). |

## NewHeap.Platform.AspNet.Proxy.Sqlite: December 2026 servicing version of Microsoft.Data.Sqlite

The package now requires `Microsoft.Data.Sqlite` 10.0.16 (11.0.1 on .NET 11). No API or schema
changes.
