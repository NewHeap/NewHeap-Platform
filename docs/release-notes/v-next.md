# v-next

## NewHeap.Platform.AspNet.Common, NewHeap.Platform.AI.Chat.PostgreSql: consumer-selected EF Core

Consumers can select EF Core 10 or 11 and matching provider packages independently of the Platform runtime target. EF 10 remains the default on .NET 10 and .NET 11; EF 11 requires .NET 11. Align all EF-dependent packages when opting in, as shown in sample case SPM-216. No Platform schema migration is required.

## NewHeap.Platform.AI.Chat: Web Push validation

Web Push rejects mismatched VAPID keys at startup on Linux, as it already does on Windows. Configure both keys from the same pair (SPM-264).

## NewHeap.Platform.Media.FileStructureStorage.PostgreSql: EF Core 11 compatibility

The same Media packages support consumer-selected EF Core 10 or 11 with the matching PostgreSQL provider. Existing EF 10 consumers keep their current dependencies.
