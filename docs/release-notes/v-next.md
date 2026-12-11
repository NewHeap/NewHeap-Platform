# v-next

## NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.AspNet, NewHeap.Platform.AI.Chat.SqlServer and NewHeap.Platform.AI.Chat.PostgreSql: people rate the assistant's answers

With `NewHeap:AI:Assistant:MessageFeedback` on (`NhAssistantOptions.MessageFeedback`, off by
default), the owner and the participants of a chat say whether an answer of the assistant helped:
`PUT conversations/{id}/messages/{messageId}/feedback` stores `up` or `down`, with `down`
optionally a reason and a text, and `DELETE` takes it back. Each person keeps one rating per
answer and reads only their own in `GET conversations/{id}`. `AddMessageFeedbackSink` forwards
each rating to the application's analytics, and the audit sink receives
`MessageFeedbackGiven` and `MessageFeedbackWithdrawn` without the text. Agent threads keep their
proposal feedback.

| Breaking change | Required action |
| --- | --- |
| The `MessageFeedback` migrations add the table `AssistantMessageFeedback` on SQL Server and PostgreSQL. | Apply the assistant migrations before the new version starts (`RunMigrations`, or your deployment's migration step). |
| `NhAssistantAuditEventKind` has the values `MessageFeedbackGiven` and `MessageFeedbackWithdrawn`. | Handle or ignore them in an `INhAssistantBusinessAuditSink` that switches over every kind. |
