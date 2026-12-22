# Cases domain · v8.64.1
Product doc: docs/Cases-Product.md

## Glossary   <!-- draft -->
- **Case type** (`DbCaseType`): a process definition: JSON `DataSchema`, form `Layout`, `Config`, `Tags`, who may create it (`CanCreateRoles`), menu placement (`IsMenuItem`).
- **Category** (`DbCategory`): grouping of case types.
- **Case** (`DbCase`): one instance of a case type, owned by a customer (`Owner`, `ContactMeta`).
- **Draft**: a created but not yet submitted case (`DbCase.Draft = true`).
- **Checkpoint type** (`DbCheckpointType`): a named step of a case type with a `CaseStatus` and a `Private` flag.
- **Checkpoint** (`DbCheckpoint`): a case's visit to a checkpoint type; the case points to its current one (`CheckpointId`) and the last non-private one (`PublicCheckpointId`).
- **Status** (`CaseStatus`): Submitted · InProgress · Completed · Deleted, defined on the checkpoint type ("the status for the customer").
- **Data / public data** (`DbCaseData`): versioned JSON payloads; `DataId` is the latest (back-office) version, `PublicDataId` the version the owner sees.
- **Approval** (`DbCaseApproval`): Approve/Reject decision; `Committed=false` means rolled back.
- **Assignment** (`AssignedTo`): the back-office user currently working the case.
- **Channel**: origin of a case: `External` (my API), `Managed` (manage API); legacy `Customer`/`Agent`.
- **Reference number**: human-readable number from the `ReferenceNumberSequence` DB sequence.
- **Relation key**: correlation key between cases, mirrored in metadata `ExternalCorrelationKey`.
- **Group** (`GroupId`): branch/team of the back-office user (claim `group_id`).
- **Access rule** (`DbCaseAccessRule`): grants a role/group/user a level (Read/Manage/Administer?) on a case, case type or checkpoint type.
- **Notification subscription**: a back-office user's subscription to a case type (`Subscriber`).
- **Query** (`DbQuery`): a saved case-list filter of a user.
- **Bookmark**: a paused workflow waiting for a human action: Approval, Assignment, Edit, Action (`AwaitApprovalBookmark`, `AwaitAssignmentBookmark`, `AwaitEditBookmark`, `AwaitActionBookmark`).
- **Reject reasons**: workflow variable `RejectReasons` listing selectable rejection reasons.
- **Actor** (`UserActor` / `AuditMeta`): who did something; a system client is an actor too.
- **Priority**: Urgent · Normal.

## Status lifecycles   <!-- draft -->
**Case status** = `CheckpointType.Status` of the case's current checkpoint. No code assigns a `CaseStatus` directly; it changes only when a new checkpoint is added in `AddCheckpoint` (src/Indice.Features.Cases.Core/Services/CaseMessageService/BaseCaseMessageService.cs). Transitions are therefore defined by the workflow, not by an enum state machine.
- **(none) → Submitted checkpoint, Draft=true**: on create; `BaseCaseService` sends `CheckpointTypeName = "Submitted"` (src/Indice.Features.Cases.Core/Services/BaseCaseService.cs).
- **Draft=true → Draft=false**: `Submit()` by owner (src/Indice.Features.Cases.Core/Services/MyCaseService.cs, also copies `DataId` to `PublicDataId`) or back office (src/Indice.Features.Cases.Core/Services/AdminCaseService.cs); then `CaseSubmittedEvent` starts the workflow.
- **any checkpoint → any checkpoint of the same case type**: workflow `SendMessageActivity` → `POST manage/workflow-integration/{id}/send-message` (src/Indice.Features.Cases.Server/Endpoints/IntegrationHandlers.cs). Same code as current = no-op.
- **→ Completed** (first time): sets `CompletedBy`, fast-forwards `PublicDataId = DataId`, clears `AssignedTo`.
- **Private checkpoint**: `PublicCheckpointId` (what the customer sees) is not moved.
- **Deleted**: only read: owners' lists hide cases whose public checkpoint is Deleted (MyCaseService.cs); dashboard counts it.
- **Draft delete**: `DeleteDraft` hard-deletes, only while `Draft` and only by the creator (AdminCaseService.cs).

**Approval**: `AddApproval` inserts `Committed=true`; `RollbackApproval` sets `Committed=false` (src/Indice.Features.Cases.Core/Services/CaseApprovalService.cs), triggered by workflow activities `AutoApproveActivity`, `AwaitApprovalActivity`, `RemovePreviousApprovalActivity`.

**Assignment**: set by `AssignCase` (`AwaitAssignmentActivity`, `AssignCaseToUserActivity`), cleared by `RemoveAssignment` (`RemoveAssignmentActivity`, `block-previous-approver`) or on Completed.

## Business rules and invariants   <!-- review -->
- Every case type must have a checkpoint type with code `Submitted`; it cannot be renamed, moved or deleted (src/Indice.Features.Cases.Core/Services/CheckpointTypeService.cs).
- A checkpoint type's `Status`, `Private` flag or case type cannot change once cases used it; it cannot be deleted while used (CheckpointTypeService.cs).
- Checkpoint type codes are unique per case type (CheckpointTypeService.cs); case type codes are unique and immutable (src/Indice.Features.Cases.Core/Services/CaseTypeService.cs).
- A case type with cases cannot be deleted (CaseTypeService.cs); a category used by case types cannot be deleted (CategoryService.cs).
- Case data must validate against the case type `DataSchema` when present, else "Data validation error." (BaseCaseMessageService.cs).
- A checkpoint name in a message must exist for that case type; reply-to comments must belong to the case (BaseCaseMessageService.cs).
- Only drafts can be submitted or deleted (MyCaseService.cs, AdminCaseService.cs).
- An access rule needs exactly one member (role/group/user) and a valid resource combination (src/Indice.Features.Cases.Server/Endpoints/Validators/AdminAccessRulesValidators.cs).
- Only system clients/admins (`UserActor.IsAdmin`) create global access rules, or update/delete rules not scoped to a case; case-scoped rules are open to anyone the endpoint admits (src/Indice.Features.Cases.Core/Services/AccessRuleService.cs).
- Back-office workflow actions require the bookmark's role (src/Indice.Features.Cases.Server/Endpoints/AdminWorkflowInvokerHandlers.cs).
- Elevated users (admin/system) bypass access rules in lists and dashboard when `ByPassAccessRulesForElevatedUsers` (AdminCaseService.cs, AdminDashboardService.cs).

## Open questions
- Which business states may follow which (e.g. may a Completed case be reopened)? Code allows any checkpoint change the workflow sends.
- Is `Deleted` ever set, or only reserved? No code moves a case to a Deleted checkpoint except a workflow.
- Should creating a case type auto-create its `Submitted` checkpoint type? `CaseTypeService.Create` does not, so the first case of a new type fails.
- What do `DbCaseAccessRule.AccessLevel` int values mean? Assumed to match `CasesAccessLevel` (0 Read, 1 Manage, 2 Administer).
- Should `CasesAdministrator` (not only `Admin`) create global access rules? The endpoint admits Administer level but `AccessRuleService.Create` demands `IsAdmin`/system.
- Must a failed workflow start un-submit the case? `Draft=false` is saved before `StartWorkflowHandler` runs.
