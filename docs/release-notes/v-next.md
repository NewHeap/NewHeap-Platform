# v-next

## @newheap/platform-ai-chat: thumbs under the assistant's answers

On a server that reports `messageFeedback` in `GET status`, the panel shows
`nh-assistant-message-feedback` under every finished answer of a chat: a thumb up and a thumb
down, and after a thumb down an optional reason and text. `NhAssistantApiService` has
`giveMessageFeedback` and `withdrawMessageFeedback`, `Message` has `canGiveFeedback` and
`feedback`, and `nh-assistant-thread` takes `messageFeedback`. Nothing changes on other servers.

| Breaking change | Required action |
| --- | --- |
| `NhAssistantIconName` has the names `thumb-up` and `thumb-down`. | Add them to an exhaustive `Record<NhAssistantIconName, string>` of your own; `NH_ASSISTANT_ICONS` stays partial. |
