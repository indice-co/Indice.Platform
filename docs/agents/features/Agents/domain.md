# Agents domain · v8.64.1
Product doc: docs/Agents-Product.md (currently empty)

## Glossary   <!-- draft -->
- **Agent**: a routable unit of behaviour = keyed MAF `Workflow` + `AgentInfo` metadata (name, description, content types, capabilities, icon). Names in `AgentsConstants.AgentNames`: `auto`, `knowledge`, `operator`, `demo`.
- **auto (master router)**: not a workflow; `IntentRouterService` picks the agent for each turn from `AgentInfoRegistry`.
- **knowledge agent**: the Dex RAG pipeline (classify → rewrite → retrieve → rerank → compose).
- **operator agent**: human-in-the-loop workflow over an external case (`AddOperatorWorkflow`); "Cases workflow" in XML docs.
- **Dex**: internal codename of the reference assistant/UI; default display name (`AgentsUIOptions.AssistantName`).
- **Step**: a MAF `Executor` in a workflow (`Workflows/Steps/`); its user-facing label comes from `AgentMessageLocalizer` (`Step*` resources).
- **Port / request port**: a workflow pause awaiting user input (`Workflows/Ports/*RequestPort.cs`: challenge, OTP, operation, user input, payment); surfaced as a function-call part (`AgentsConstants.MediaTypes.FunctionCallPort`).
- **Checkpoint**: persisted workflow state (`DbCheckpoint`) that lets a paused run resume on the next turn.
- **System-one**: optional fast decision model consulted by the router before the reasoning model (`SystemOneOptions`).
- **Conversation / chat session**: `DbConversation`; a **turn** = one user + one assistant `DbMessage`.
- **Topic**: `ChatTopic` (`ReferenceId`, `ReferenceType`) grounding a conversation on an external record.
- **Guest**: anonymous caller given an ephemeral token via the `urn:indice:guest` grant (`GuestSession`).
- **Document / Chunk / Citation**: knowledge source → embedded fragment → fragment cited by an answer.
- **Taxonomy**: allowed `Categories` and `Languages`; filters retrieval and constrains the intent classifier.
- **Intent / in scope / purpose_of_agent**: classifier output; `purpose_of_agent` routes to `PurposeResponder`, out-of-scope to `OutOfScopeResponder`.
- **Grounding (strict)**: composer refuses answers not supported by retrieved context (`Pipeline.StrictGrounding`).
- **Profile**: `DbProfile` claims snapshot + preferences (language, response style, categories).
- **Ownership challenge / OTP**: operator-agent verification that the user owns the case (`AuthenticationStep`, `OtpCodeValidatorStep`).
- **Customer data / data card**: case fields resolved by `ICustomerDataResolver`, rendered as HTML via `ICustomerDataCardRenderer`.
- **Usage guard**: per-session / per-user limits (`IUsageGuardService`).

## Status lifecycles   <!-- draft -->
- **`DocumentStatus`** (`Core/Models/DocumentStatus.cs`): default `Pending` (`DbDocumentMap.cs`); `DocumentsService.ReplaceAsync` writes new documents directly as `Ingested` (`Core/Services/DocumentsService.cs`). **`Failed` is never set**, and `Pending` is never observed by readers, since replace is one set-based write.
- **Conversation flags** (`DbConversation.ReadOnly`, `Hidden`): default false. `IConversationStore.SetReadOnlyAsync` / `SetVisibilityAsync` exist (`Core/Services/ConversationStore.cs`) but have **no callers**; `ReadOnly` blocks new turns (`ChatsService.cs`, code `CONVERSATION_READ_ONLY`), `Hidden` removes the session from every read path.
- **Operator workflow** (`AddOperatorWorkflow`): operation selection → (case reference prompt) → data retrieval → ownership challenge ⇄ validate (≤ `MaxOwnershipValidationAttempts`) → OTP send ⇄ validate (≤ `MaxOtpValidationAttempts`) → data card → payment method → completed. Exceeding attempts yields `OperationState.End` (`AuthenticationStep.cs`, `OtpCodeValidatorStep.cs`).

## Business rules and invariants   <!-- review -->
- A user only sees their own conversations: list/get/load/delete/like filter `UserId == sub` (plus `!Hidden` on reads); `GetHistoryAsync` filters by conversation id only and relies on the caller having checked ownership (`Core/Services/ConversationStore.cs`).
- New turn rejected when `MessageCount + 2 > MaxMessagesPerSession` or tokens ≥ `MaxTokensPerSession`; new session rejected when sessions ≥ `MaxSessionsPerUser`; ≤ 0 disables each (`Core/Services/UsageGuardService.cs`). Limit replies are not persisted (`AgentsOptions.SessionOptions`).
- Chat request: `Text` required unless `Topic.ReferenceId` is set; `Text` ≤ 2000; ≤ 1 text part; part content types limited to `text/*`, `image/*` (magic-byte checked), `application/json`, `application/vnd.indice*+json` (`Server/Endpoints/MyChatsValidators.cs`).
- Anonymous chat creation only when `AllowAnonymousChatCreation`; guest subject becomes the conversation owner (`Server/Endpoints/MyChatsHandlers.cs`).
- Ingestion: category and language must be in the taxonomy (`TAXONOMY_INVALID`); unchanged `ContentHash` ⇒ skipped (`unchanged`); empty content ⇒ `EMPTY_DOCUMENT`; only `MarkdownFaq` and `Markdown` types (`Core/Workflows/Ingestion/IngestionPipeline.cs`).
- `DbDocument.Source` is unique; `(DocumentId, ChunkIndex)` is unique (`Data/Mappings/DbDocumentMap.cs`, `DbChunkMap.cs`).
- Private documents' sources are served only to authenticated users (`Server/Endpoints/SourcesHandlers.cs`).
- Ingestion endpoints require scope `ingest` or role `AgentsAdmin` or admin (`Server/Endpoints/IngestionApi.cs`).

## Open questions
- [business] Is the operator agent (case lookup, ownership/OTP, demo payment) a product feature or a demo? Its defaults include specific payment methods and a Greek label (`CustomerWorkflowOptions.PaymentMethods`).
- [business] Who sets a conversation `ReadOnly` or `Hidden`? No caller exists; is "delete" meant to hide (soft delete) instead of removing?
- [business] Intended default limits (10 messages = 5 questions/session, 20 sessions/user, 40k tokens) — product decisions or placeholders?
- [business] Should `DocumentStatus.Failed`/`Pending` be used (async ingestion), or be removed?
- [business] Default taxonomy (`policy`, `faq`, `identity`, `purpose_of_agent`; `en, el, de, fr, es`) — sensible defaults or Dex-specific?
