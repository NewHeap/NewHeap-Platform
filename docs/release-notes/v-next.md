# v-next

## NewHeap.Platform.AspNet.Common: background-operation database diagnostics

| Breaking change | Required action |
| --- | --- |
| `INhDbLogService` adds `LogAsync(Guid? divisionId, string message, ...)` and background failures now write exception details to `NhLog`. | Implement the overload in custom services, apply custom overrides to it, preserve null as global, and review audit-log access and retention. Standard `NhDbLogService` supplies the implementation. |

Non-HTTP operation detail reads expose `FailureDetails` through the log service's
`GetLatestMessageAsync`. Custom log services can implement this optional read method;
its default returns null. Both JSON serializers ignore the field, so consumer
endpoints explicitly project it into their own authorized response contracts.
